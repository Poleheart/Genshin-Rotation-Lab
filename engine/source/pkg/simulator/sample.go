package simulator

import (
	"context"
	"encoding/json"
	"encoding/json/jsontext"
	"os"
	"strconv"

	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"github.com/genshinsim/gcsim/pkg/gcs/ast"
	"github.com/genshinsim/gcsim/pkg/gcs/eval"
	"github.com/genshinsim/gcsim/pkg/model"
	"github.com/genshinsim/gcsim/pkg/simulation"
	"github.com/genshinsim/gcsim/pkg/worker"
	"google.golang.org/protobuf/types/known/structpb"
)

// GenerateSampleWithSeed will run one simulation with debug enabled using the given seed and output
// the debug log. Used for generating debug for min/max runs
func GenerateSampleWithSeed(cfg string, seed uint64, opts Options) (*model.Sample, error) {
	return GenerateTrackedSample(cfg, seed, opts, nil)
}

// runSample produces the same frame stream for the server and the CLI. Only the
// server needs a materialized protobuf value for every node of the event tree.
func runSample(cfg string, seed uint64, opts Options, tape *labtrace.Tape) (*model.Sample, glog.EventArr, error) {
	file := ast.NewFile()
	simcfg, gcsl, err := Parse(file, cfg)
	if err != nil {
		return nil, nil, err
	}

	c, err := simulation.NewCore(int64(seed), true, simcfg)
	if err != nil {
		return nil, nil, err
	}
	if opts.DecisionPath != "" {
		c.EnemyDecisions = &labtrace.EnemyLog{}
	}
	if tape != nil {
		tape.Bind(&c.F)
		c.Trace = tape
		c.Tasks.TraceTask = tape.Task
		c.Player.Trace = tape
		if c.Rules != nil {
			c.Rules.Tape = tape
		}
		c.Log.(*glog.Ctrl).Observe = tape.Log
	}
	if opts.SpatialPath != "" {
		scene := c.Combat.RecordScene(seed, &c.F)
		log := c.Log.(*glog.Ctrl)
		prior := log.Observe
		log.Observe = func(raw, actor int, channel, name string) {
			if channel == "damage" {
				scene.Damage()
			}
			if prior != nil {
				prior(raw, actor, channel, name)
			}
		}
	}
	eval, err := eval.NewEvaluator(file, gcsl, c)
	if err != nil {
		return nil, nil, err
	}
	// create a new simulation and run
	s, err := simulation.New(simcfg, eval, c)
	if err != nil {
		return nil, nil, err
	}
	s.LabDamageTrial = opts.DamageTrial && tape == nil && opts.SpatialPath == ""
	_, err = s.Run()
	if err != nil {
		return nil, nil, err
	}

	if scene := c.Combat.Scene; scene != nil {
		scene.Finish()
		file, err := os.Create(opts.SpatialPath)
		if err != nil {
			return nil, nil, err
		}
		err = json.NewEncoder(file).Encode(scene)
		closeErr := file.Close()
		if err != nil {
			return nil, nil, err
		}
		if closeErr != nil {
			return nil, nil, closeErr
		}
	}
	if rows := c.EnemyDecisions.Drain(); len(rows) > 0 {
		data, err := json.Marshal(rows)
		if err != nil {
			return nil, nil, err
		}
		if err = os.WriteFile(opts.DecisionPath, data, 0600); err != nil {
			return nil, nil, err
		}
	}

	chars, err := GenerateCharacterDetails(simcfg)
	if err != nil {
		return nil, nil, err
	}

	sample := &model.Sample{
		Config:           cfg,
		InitialCharacter: simcfg.InitialChar.String(),
		CharacterDetails: chars,
		Seed:             strconv.FormatUint(seed, 10),
		TargetDetails:    make([]*model.Enemy, len(simcfg.Targets)),
	}

	for i := range simcfg.Targets {
		target := &simcfg.Targets[i]
		resist := make(map[string]float64)
		for k, v := range target.Resist {
			resist[k.String()] = v
		}

		sample.TargetDetails[i] = &model.Enemy{
			Level:  int32(target.Level),
			HP:     target.HP,
			Resist: resist,
			Pos: &model.Coord{
				X: target.Pos.X,
				Y: target.Pos.Y,
				R: target.Pos.R,
			},
			ParticleDropThreshold: target.ParticleDropThreshold,
			ParticleDropCount:     target.ParticleDropCount,
			ParticleElement:       target.ParticleElement.String(),
			Name:                  target.MonsterName,
			Modified:              target.Modified,
		}
	}

	return sample, c.Log.(*glog.Ctrl).Recorded(), nil
}

// SaveSample writes the existing JSON schema without decoding the log into
// maps, reboxing each field as a structpb and then walking it a third time.
// Keep object names sorted as in protojson: report labels use their key order.
func SaveSample(cfg string, seed uint64, opts Options, tape *labtrace.Tape, output string, gz bool) error {
	sample, logs, err := runSample(cfg, seed, opts, tape)
	if err != nil {
		return err
	}
	data, err := sample.MarshalJSON()
	if err != nil {
		return err
	}
	if len(logs) == 0 {
		return model.WriteJSON(output, data, gz)
	}
	// Split only at event boundaries. Keep the order of same-frame hits and
	// finish validation before opening the destination. A serial CPU budget
	// uses the same code without starting any encoding goroutines.
	const chunk = 512
	n := (len(logs) + chunk - 1) / chunk
	parts := make([][]byte, 1, n+1)
	parts[0] = append(data[:len(data)-1], `,"logs":`...)
	err = worker.Ordered(context.Background(), n, 4, func(i int) glog.EventArr {
		return logs[i*chunk : min((i+1)*chunk, len(logs))]
	}, func(i int, events glog.EventArr) ([]byte, error) {
		raw, err := events.MarshalJSON()
		if err != nil {
			return nil, err
		}
		part, err := jsontext.AppendFormat(make([]byte, 0, len(raw)+1), raw, jsontext.ReorderRawObjects(true))
		if err != nil {
			return nil, err
		}
		if i > 0 {
			part[0] = ','
		}
		if i+1 < n {
			part = part[:len(part)-1]
		} else {
			part = append(part, '}')
		}
		return part, nil
	}, func(part *[]byte) { parts = append(parts, *part) })
	if err != nil {
		return err
	}
	return model.WriteJSONParts(output, gz, parts...)
}

func GenerateTrackedSample(cfg string, seed uint64, opts Options, tape *labtrace.Tape) (*model.Sample, error) {
	sample, recorded, err := runSample(cfg, seed, opts, tape)
	if err != nil {
		return nil, err
	}
	logs, err := recorded.MarshalJSON()
	if err != nil {
		return nil, err
	}
	var events []map[string]any
	if err := json.Unmarshal(logs, &events); err != nil {
		return &model.Sample{}, err
	}
	sample.Logs = make([]*structpb.Struct, len(events))
	for i, event := range events {
		es, err := structpb.NewStruct(event)
		if err != nil {
			return &model.Sample{}, err
		}
		sample.Logs[i] = es
	}
	return sample, nil
}

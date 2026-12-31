package simulator

import (
	"encoding/json"
	"os"
	"strconv"

	"github.com/genshinsim/gcsim/pkg/core/glog"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"github.com/genshinsim/gcsim/pkg/gcs/ast"
	"github.com/genshinsim/gcsim/pkg/gcs/eval"
	"github.com/genshinsim/gcsim/pkg/model"
	"github.com/genshinsim/gcsim/pkg/simulation"
	"google.golang.org/protobuf/types/known/structpb"
)

// GenerateSampleWithSeed will run one simulation with debug enabled using the given seed and output
// the debug log. Used for generating debug for min/max runs
func GenerateSampleWithSeed(cfg string, seed uint64, opts Options) (*model.Sample, error) {
	return GenerateTrackedSample(cfg, seed, opts, nil)
}

func GenerateTrackedSample(cfg string, seed uint64, opts Options, tape *labtrace.Tape) (*model.Sample, error) {
	file := ast.NewFile()
	simcfg, gcsl, err := Parse(file, cfg)
	if err != nil {
		return &model.Sample{}, err
	}

	c, err := simulation.NewCore(int64(seed), true, simcfg)
	if err != nil {
		return &model.Sample{}, err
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
		return nil, err
	}
	// create a new simulation and run
	s, err := simulation.New(simcfg, eval, c)
	if err != nil {
		return &model.Sample{}, err
	}
	_, err = s.Run()
	if err != nil {
		return &model.Sample{}, err
	}

	if scene := c.Combat.Scene; scene != nil {
		scene.Finish()
		file, err := os.Create(opts.SpatialPath)
		if err != nil {
			return nil, err
		}
		err = json.NewEncoder(file).Encode(scene)
		closeErr := file.Close()
		if err != nil {
			return nil, err
		}
		if closeErr != nil {
			return nil, closeErr
		}
	}
	if rows := c.EnemyDecisions.Drain(); len(rows) > 0 {
		data, err := json.Marshal(rows)
		if err != nil {
			return nil, err
		}
		if err = os.WriteFile(opts.DecisionPath, data, 0600); err != nil {
			return nil, err
		}
	}

	// capture the log
	logs, err := c.Log.Dump()
	if err != nil {
		return &model.Sample{}, err
	}

	// TODO: Log.Dump() should not marshal the data. Embedding json as a string in json is just bad
	var events []map[string]any
	if err := json.Unmarshal(logs, &events); err != nil {
		return &model.Sample{}, err
	}

	chars, err := GenerateCharacterDetails(simcfg)
	if err != nil {
		return &model.Sample{}, err
	}

	sample := &model.Sample{
		Config:           cfg,
		InitialCharacter: simcfg.InitialChar.String(),
		CharacterDetails: chars,
		Seed:             strconv.FormatUint(seed, 10),
		TargetDetails:    make([]*model.Enemy, len(simcfg.Targets)),
		Logs:             make([]*structpb.Struct, len(events)),
	}

	sample.TargetDetails = make([]*model.Enemy, len(simcfg.Targets))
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

	for i, event := range events {
		es, err := structpb.NewStruct(event)
		if err != nil {
			return &model.Sample{}, err
		}
		sample.Logs[i] = es
	}
	return sample, err
}

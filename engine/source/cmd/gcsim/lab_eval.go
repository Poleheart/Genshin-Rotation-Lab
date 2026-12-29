// RotationLab extension. AGPL-3.0-or-later.
package main

import (
	"context"
	"encoding/json"
	"fmt"
	"github.com/genshinsim/gcsim/pkg/agg"
	"github.com/genshinsim/gcsim/pkg/core/event"
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/core/rotation"
	"github.com/genshinsim/gcsim/pkg/core/rules"
	"github.com/genshinsim/gcsim/pkg/gcs/ast"
	"github.com/genshinsim/gcsim/pkg/gcs/eval"
	"github.com/genshinsim/gcsim/pkg/model"
	"github.com/genshinsim/gcsim/pkg/simulation"
	"github.com/genshinsim/gcsim/pkg/simulator"
	"google.golang.org/protobuf/encoding/protojson"
	"math/rand/v2"
	"os"
	"strconv"
)

// Keep the desktop and optimizer on the same PCG stream. Aggregate in
// sample order, and replay the first member of this batch for the timeline.
func labSeededRun(filename string, seed uint64, batch *rotation.Batch, onEnd func([]info.Target)) (*model.SimulationResult, error) {
	text, err := simulator.ReadConfig(filename)
	if err != nil {
		return nil, err
	}
	file := ast.NewFile()
	cfg, actions, err := simulator.Parse(file, text)
	if err != nil {
		return nil, err
	}
	n := cfg.Settings.Iterations
	if n < 1 || n > 1000 {
		return nil, fmt.Errorf("种子模式允许 1 到 1000 个样本")
	}
	cfg.Settings.NumberOfWorkers = 1
	cfg.OnEncounterEnd = onEnd
	if cfg.Rotation != nil {
		cfg.Rotation.Batch = batch
	}
	rng := rand.NewPCG(seed, 0x524f544154494f4e)
	seeds := make([]int64, n)
	for i := range seeds {
		seeds[i] = int64(rng.Uint64())
	}
	res, err := simulator.RunWithSeededConfig(context.Background(), file, text, cfg, actions, seeds)
	if err != nil {
		return nil, err
	}
	res.SampleSeed = strconv.FormatUint(uint64(seeds[0]), 10)
	return res, nil
}

type labTrace struct {
	ElementSteps []rules.ElementRecord `json:"elementSteps,omitempty"`
	Rules        []*rules.Record       `json:"rules,omitempty"`
	Frames       map[int][]any         `json:"frames"`
	Hits         [][]any               `json:"hits"`
	// Do not reinterpret hits[][0]: older plans use the settlement clock.
	Contacts    []int `json:"contacts,omitempty"`
	TargetSlots []int `json:"targetSlots,omitempty"`
}

// Keep the same seeds and aggregation order for every candidate. No full debug log.
func labEvaluate(filename string) error {
	var query struct {
		RuleTrace    bool
		ElementSteps bool
		Seed         uint64
		Frames       []int
		Hits         bool
	}
	if err := json.NewDecoder(os.Stdin).Decode(&query); err != nil {
		return err
	}
	raw, err := os.ReadFile(filename)
	if err != nil {
		return err
	}
	file := ast.NewFile()
	cfg, actions, err := simulator.Parse(file, string(raw))
	if err != nil {
		return err
	}
	var aggs []agg.Aggregator
	for _, factory := range agg.Aggregators() {
		a, err := factory.New(cfg)
		if err != nil {
			return err
		}
		aggs = append(aggs, a)
	}
	if cfg.Settings.Iterations < 1 || cfg.Settings.Iterations > 1000 {
		return fmt.Errorf("invalid iterations")
	}
	rng := rand.NewPCG(query.Seed, 0x524f544154494f4e)
	traces := make([]labTrace, cfg.Settings.Iterations)
	if cfg.Rotation != nil {
		cfg.Rotation.Batch = &rotation.Batch{}
	}
	for i := range traces {
		team := cfg.Copy()
		c, err := simulation.NewCore(int64(rng.Uint64()), false, team)
		if err != nil {
			return err
		}
		ev, err := eval.NewEvaluator(file, actions.Copy(), c)
		if err != nil {
			return err
		}
		s, err := simulation.New(team, ev, c)
		if err != nil {
			return err
		}
		if len(query.Frames) > 0 {
			s.LabFrames = make(map[int][]any)
			for _, f := range query.Frames {
				s.LabFrames[f] = nil
			}
			traces[i].Frames = s.LabFrames
		}
		if query.ElementSteps && c.Elements != nil && len(query.Frames) > 0 {
			// Only the explicitly requested frames are retained. No combat
			// logfile, second evaluation or additional passive query.
			c.Elements.Debug = true
			c.Elements.Detail = c.Elements.Trace
			c.Elements.Log = func(r rules.ElementRecord) {
				if _, wanted := s.LabFrames[r.Frame]; wanted {
					traces[i].ElementSteps = append(traces[i].ElementSteps, r)
				}
			}
		}
		if query.RuleTrace && c.Rules != nil {
			c.Rules.Detail = true
			c.Rules.Save = true
		}
		if query.Hits {
			c.Events.Subscribe(event.OnDamageRecorded, func(args ...any) {
				atk := args[1].(*info.AttackEvent)
				hit := atk.MeasureHit(c.F, args[0].(info.Target), args[2].(float64), args[3].(bool))
				traces[i].Contacts = append(traces[i].Contacts, hit.Contact)
				if c.Combat.PhaseTargets {
					traces[i].TargetSlots = append(traces[i].TargetSlots, hit.Slot)
				}
				traces[i].Hits = append(traces[i].Hits, hit.Row)
			}, "lab-optimizer")
		}
		res, err := s.Run()
		if err != nil {
			return err
		}
		if c.Rules != nil {
			traces[i].Rules = c.Rules.Records
		}
		summary := agg.Summarize(&res)
		for _, a := range aggs {
			a.Add(&summary)
		}
	}
	st := &model.SimulationStatistics{}
	for _, a := range aggs {
		a.Flush(st)
	}
	stats, err := (protojson.MarshalOptions{EmitDefaultValues: true}).Marshal(st)
	if err != nil {
		return err
	}
	reply := map[string]any{"stats": json.RawMessage(stats), "samples": traces}
	if cfg.Rotation != nil {
		reply["inputBatch"] = cfg.Rotation.Batch.Totals()
	}
	return json.NewEncoder(os.Stdout).Encode(reply)
}

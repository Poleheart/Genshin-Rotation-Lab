// Android offline entry for RotationLab, AGPL-3.0-or-later.
// Compiled with the desktop's evaluation, debug, rule and live driver files.
// Only fixed filenames inside the process working directory are accepted.
package main

import (
	"context"
	"encoding/json"
	"errors"
	"fmt"
	"os"
	"regexp"
	"runtime"
	"strconv"
	"time"

	"github.com/genshinsim/gcsim/pkg/blueprint"
	"github.com/genshinsim/gcsim/pkg/core/rotation"
	"github.com/genshinsim/gcsim/pkg/gcs/ast"
	"github.com/genshinsim/gcsim/pkg/model"
	"github.com/genshinsim/gcsim/pkg/simulator"
)

const (
	config     = "config.txt"
	sampleFile = "sample.json"
)

func main() {
	// Do not leave an orphaned simulation behind after a system process kill.
	if runtime.GOOS == "android" {
		parent := os.Getppid()
		go func() {
			for range time.Tick(2 * time.Second) {
				if parent <= 1 || os.Getppid() != parent {
					os.Exit(1)
				}
			}
		}()
	}
	if err := run(); err != nil {
		fmt.Fprintln(os.Stderr, err)
		os.Exit(1)
	}
}

func run() error {
	// pkg/enemy reads "-c config.txt" during initialization, before main.
	// It must see the same #lab header as the desktop executable.
	if len(os.Args) != 4 || os.Args[2] != "-c" || os.Args[3] != config {
		return errors.New("模拟请求格式无效")
	}
	if os.Args[1] == "rules" {
		return labRules()
	}
	// simulator.ReadConfig supports file imports on desktop. An imported
	// mobile plan must never expand a path from its user-editable script.
	data, err := os.ReadFile(config)
	if err != nil {
		return err
	}
	if regexp.MustCompile(`(?m)^[\t ]*import[\t ]+`).Match(data) {
		return errors.New("手机排轴不支持脚本引用外部文件，请将动作直接写入方案")
	}
	if _, err := os.Stat("blueprints.json"); err == nil {
		if err = blueprint.Load("blueprints.json"); err != nil {
			return err
		}
	} else if !os.IsNotExist(err) {
		return err
	}
	// Check the parsed settings, including any extra options in a custom
	// rotation. A plan cannot raise the worker count or override plan limits.
	cfg, _, err := simulator.Parse(ast.NewFile(), string(data))
	if err != nil {
		return err
	}
	settings := cfg.Settings
	if settings.Iterations < 1 || settings.Iterations > 1000 ||
		settings.Duration < 1 || settings.Duration > 600 ||
		settings.NumberOfWorkers < 1 || settings.NumberOfWorkers > 4 {
		return errors.New("请将样本数设为 1～1000、模拟时长设为 1～600 秒，且并行数不超过 4")
	}
	switch os.Args[1] {
	case "live":
		return liveTrial()
	case "eval":
		return labEvaluate(config)
	case "run":
		var req struct {
			Seed                  uint32
			Track, Spatial, Trace bool
		}
		dec := json.NewDecoder(os.Stdin)
		dec.DisallowUnknownFields()
		if err := dec.Decode(&req); err != nil {
			return err
		}
		return simulate(uint64(req.Seed), req.Track, req.Spatial, req.Trace)
	}
	return errors.New("未知的离线模拟操作")
}

func simulate(seed uint64, track, spatial, trace bool) error {
	var encounter encounterBatch
	opts := simulator.Options{ConfigPath: config, OnEncounterEnd: encounter.observe}
	if track {
		opts.InputBatch = &rotation.Batch{}
	}
	var result *model.SimulationResult
	var err error
	if seed != 0 {
		result, err = labSeededRun(config, seed, opts.InputBatch, opts.OnEncounterEnd)
	} else {
		result, err = simulator.Run(context.Background(), opts)
	}
	if err != nil {
		return err
	}
	opts.OnEncounterEnd = nil
	if err = encounter.save(sampleFile+".encounter"); err != nil {
		return err
	}
	if batch := opts.InputBatch; batch != nil {
		data, err := json.Marshal(batch.Totals())
		if err != nil {
			return err
		}
		if err = os.WriteFile(sampleFile+".inputs", data, 0600); err != nil {
			return err
		}
		opts.InputBatch = nil
	}
	stats, err := result.MarshalJSON()
	if err != nil {
		return err
	}
	if err = os.WriteFile("stats.json", stats, 0600); err != nil {
		return err
	}
	opts.DecisionPath = sampleFile + ".decisions"
	if spatial {
		opts.SpatialPath = "spatial.json"
	}
	if trace {
		return writeTrackedSample("query.json", seed, result.SampleSeed, sampleFile, config, false, opts)
	}
	replaySeed, err := strconv.ParseUint(result.SampleSeed, 10, 64)
	if err != nil {
		return err
	}
	text, err := simulator.ReadConfig(config)
	if err != nil {
		return err
	}
	sample, err := simulator.GenerateSampleWithSeed(text, replaySeed, opts)
	if err != nil {
		return err
	}
	return sample.Save(sampleFile, false)
}

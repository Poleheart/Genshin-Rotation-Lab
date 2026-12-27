// The batch and optimizer never receive the recorder. Sample n is replayed
// once with the nth PCG seed and the exact same loaded program.
package main

import (
	"encoding/json"
	"fmt"
	"github.com/genshinsim/gcsim/pkg/blueprint"
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"github.com/genshinsim/gcsim/pkg/simulator"
	"math/rand/v2"
	"os"
	"strconv"
)

func writeTrackedSample(query string, batch uint64, first, output, config string, gz bool, opts simulator.Options) error {
	data, err := os.ReadFile(query)
	if err != nil {
		return err
	}
	var q labtrace.Query
	if err = json.Unmarshal(data, &q); err != nil {
		return err
	}
	if err = q.Check(); err != nil {
		return err
	}
	seed, err := strconv.ParseUint(first, 10, 64)
	if err != nil {
		return err
	}
	if q.Sample > 1 {
		if batch == 0 {
			return fmt.Errorf("选择样本序号需要固定种子")
		}
		rng := rand.NewPCG(batch, 0x524f544154494f4e)
		for i := 0; i < q.Sample; i++ {
			seed = rng.Uint64()
		}
	}
	cfg, err := simulator.ReadConfig(config)
	if err != nil {
		return err
	}
	tape, err := labtrace.New(q, seed, nil)
	if err != nil {
		return err
	}
	blueprint.DebugPaths()
	sample, err := simulator.GenerateTrackedSample(cfg, seed, opts, tape)
	if err != nil {
		return err
	}
	sample.Save(output, gz)
	file, err := os.Create(output + ".trace")
	if err != nil {
		return err
	}
	if err = json.NewEncoder(file).Encode(tape); err != nil {
		file.Close()
		return err
	}
	return file.Close()
}

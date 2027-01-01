package main

import (
	"encoding/json"
	"flag"
	"os"
)

// Return actual registered public switches. No config is opened, simulation
// started or auto-updater consulted in this mode.
func writeLabCapabilities() error {
	flags := []string{}
	flag.VisitAll(func(f *flag.Flag) {
		switch f.Name {
		case "out", "sample", "blueprint", "lab-live", "lab-track", "lab-eval", "lab-rules", "lab-seed", "lab-spatial", "lab-trace":
			flags = append(flags, f.Name)
		}
	})
	return json.NewEncoder(os.Stdout).Encode(map[string]any{
		"format": "rotationlab/engine", "contract": 1, "version": "18E.2", "flags": flags,
		"features": []string{"enemy-behavior", "enemy-incoming", "enemy-chain", "enemy-lure", "enemy-hunt", "enemy-part-power", "enemy-defeat", "enemy-encounter", "interactive-feedback", "normal-history", "normal-forms", "normal-targets", "enemy-decisions", "enemy-memory", "enemy-targeting", "enemy-strategy", "scene-defeat-particles", "enemy-poise", "enemy-coordination", "enemy-contact-windows", "normal-restart"},
	})
}

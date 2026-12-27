// RotationLab pure formula compiler and single-hit preview. AGPL-3.0-or-later.
package main

import (
	"encoding/json"
	"fmt"
	"io"
	"os"

	"github.com/genshinsim/gcsim/pkg/blueprint"
	"github.com/genshinsim/gcsim/pkg/core/rules"
)

func labRules() error {
	var req struct {
		Op       string
		Set      rules.ElementSet
		Elements *rules.ElementBinding
		Inputs   map[string]float64
		Source   rules.Definition
		Binding  *rules.Binding
		Frozen   json.RawMessage
		Document json.RawMessage
	}
	dec := json.NewDecoder(io.LimitReader(os.Stdin, 8<<20))
	dec.DisallowUnknownFields()
	if err := dec.Decode(&req); err != nil {
		return err
	}
	out := json.NewEncoder(os.Stdout)
	switch req.Op {
	case "element-catalog":
		return out.Encode(rules.ElementTools())
	case "element-pack":
		setup, err := rules.PackElements(req.Set)
		if err != nil {
			return err
		}
		return out.Encode(setup.ElementPackage)
	case "element-verify":
		if _, err := rules.ResolveElements(req.Elements); err != nil {
			return err
		}
		return out.Encode(true)
	case "element-compile", "element-preview":
		p, err := rules.CompileFormula(req.Source)
		if err != nil {
			return err
		}
		if req.Op == "element-compile" {
			return out.Encode(p.Package)
		}
		v, err := p.Formula(req.Inputs, true)
		if err != nil {
			return err
		}
		return out.Encode(v)
	case "catalog":
		return out.Encode(rules.Tools())
	case "manifest":
		doc, err := blueprint.Parse(req.Document)
		if err != nil {
			return err
		}
		return out.Encode(doc.RuleManifest())
	case "verify":
		if _, err := rules.Resolve(req.Binding); err != nil {
			return err
		}
		return out.Encode(true)
	case "compile", "preview":
		p, err := rules.Compile(req.Source)
		if err != nil {
			return err
		}
		if req.Op == "compile" {
			return out.Encode(p.Package)
		}
		var f rules.Frozen
		if err := json.Unmarshal(req.Frozen, &f); err != nil {
			return err
		}
		v, err := p.Evaluate(&f, true)
		if err != nil {
			return err
		}
		return out.Encode(v)
	}
	return fmt.Errorf("unknown rules action %q", req.Op)
}

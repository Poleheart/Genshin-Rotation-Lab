package rules

import (
	_ "embed"
	"encoding/json"
)

//go:embed direct.json
var direct []byte

func Template() Definition {
	var source Definition
	if err := json.Unmarshal(direct, &source); err != nil {
		panic(err)
	}
	return source
}

type Catalog struct {
	Signatures map[string][][]Unit `json:"signatures"`
	Template   Definition          `json:"template"`
	Fields     map[string]Unit     `json:"fields"`
	Probes     map[string]Unit     `json:"probes"`
}

func Tools() Catalog { return Catalog{signatures, Template(), fields, probes} }

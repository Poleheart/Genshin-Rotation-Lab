package blueprint

import (
	"github.com/genshinsim/gcsim/pkg/core/labtrace"
	"reflect"
	"strconv"
	"strings"
)

type origin = labtrace.Address

// The registry is immutable while workers are running. Mark only AFTER
// the stats run, before the single debug replay. The addresses are neither
// parsed from a user's JSON nor part of the compiled program hash.
func DebugPaths() {
	if loaded == nil {
		return
	}
	for i := range loaded.Items {
		item := &loaded.Items[i]
		tagIR(reflect.ValueOf(&item.Spec), "item/"+strconv.Itoa(i), "$")
	}
	for i := range loaded.Avatars {
		a := &loaded.Avatars[i]
		for slot, move := range a.Moves {
			if move.Graph != nil {
				tagIR(reflect.ValueOf(move.Graph), a.ID+"/"+slot, "$.character")
			}
		}
		for slot, trait := range a.Traits {
			if trait != nil {
				tagIR(reflect.ValueOf(trait), a.ID+"/"+slot, "$.character")
			}
		}
	}
}
func tagIR(v reflect.Value, unit, path string) {
	if !v.IsValid() {
		return
	}
	switch v.Kind() {
	case reflect.Pointer:
		if !v.IsNil() {
			tagIR(v.Elem(), unit, path)
		}
	case reflect.Struct:
		for i := 0; i < v.NumField(); i++ {
			f := v.Type().Field(i)
			child := v.Field(i)
			if f.Name == "Addr" && child.CanSet() {
				child.Set(reflect.ValueOf(origin{Asset: unit, Path: path}))
				continue
			}
			key := strings.Split(f.Tag.Get("json"), ",")[0]
			if !f.IsExported() || key == "-" {
				continue
			}
			if key == "" {
				key = strings.ToLower(f.Name[:1]) + f.Name[1:]
			}
			switch child.Kind() {
			case reflect.Map, reflect.Slice, reflect.Struct, reflect.Pointer:
				tagIR(child, unit, path+"."+key)
			}
		}
	case reflect.Slice:
		if v.Type().Elem().Kind() == reflect.Struct {
			for i := 0; i < v.Len(); i++ {
				tagIR(v.Index(i), unit, path+"["+strconv.Itoa(i)+"]")
			}
		}
	case reflect.Map:
		if v.Type().Key().Kind() != reflect.String || v.Type().Elem().Kind() != reflect.Struct {
			return
		}
		for _, key := range v.MapKeys() {
			elem := reflect.New(v.Type().Elem()).Elem()
			elem.Set(v.MapIndex(key))
			part := "." + key.String()
			if strings.ContainsAny(key.String(), ". []") {
				part = "['" + key.String() + "']"
			}
			tagIR(elem, unit, path+part)
			v.SetMapIndex(key, elem)
		}
	}
}

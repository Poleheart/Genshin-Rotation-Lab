package keys

// BindLabActor assigns an ID before parsing the config and starting workers.
// A process runs one plan. Reserved indices keep fixed-size character arrays safe.
func BindLabActor(slot int, id string) Char {
	key := LabActor1 + Char(slot)
	if key < LabActor1 || key > LabActor4 {
		panic("invalid character slot")
	}
	_CharNames[key] = id
	return key
}

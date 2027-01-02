package model

import (
	"compress/zlib"
	"errors"
	"io"
	"os"
)

func (s *Sample) Save(fpath string, gz bool) error {
	data, err := s.MarshalJSON()
	if err != nil {
		return err
	}
	return WriteJSON(fpath, data, gz)
}

// WriteJSON writes data to fpath, or zlib-compressed to fpath.gz.
func WriteJSON(fpath string, data []byte, gz bool) error {
	return WriteJSONParts(fpath, gz, data)
}

// WriteJSONParts writes already encoded fragments without a second copy of
// the complete document. All fragments belong to one compression stream.
func WriteJSONParts(fpath string, gz bool, parts ...[]byte) (err error) {
	mode := os.FileMode(0o644)
	if gz {
		fpath += ".gz"
		mode = 0o755
	}
	f, err := os.OpenFile(fpath, os.O_WRONLY|os.O_CREATE|os.O_TRUNC, mode)
	if err != nil {
		return err
	}
	defer func() { err = errors.Join(err, f.Close()) }()
	var w io.Writer = f
	if gz {
		zw := zlib.NewWriter(f)
		defer func() { err = errors.Join(err, zw.Close()) }()
		w = zw
	}
	for _, part := range parts {
		if _, err := w.Write(part); err != nil {
			return err
		}
	}
	return nil
}

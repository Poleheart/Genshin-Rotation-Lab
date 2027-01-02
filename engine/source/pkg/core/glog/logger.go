package glog

import (
	"log"
	"strings"

	easyjson "github.com/mailru/easyjson"
)

// Debugw
// Warnw

//nolint:staticcheck // staticcheck can't know nocopy is from easyjson and not json: https://github.com/dominikh/go-tools/issues/836
type keyVal struct {
	Key string `json:"key,nocopy"`
	Val any    `json:"val"`
}

//nolint:staticcheck // staticcheck can't know nocopy is from easyjson and not json: https://github.com/dominikh/go-tools/issues/836
//easyjson:json
type LogEvent struct {
	Event     Source         `json:"event"`
	Frame     int            `json:"frame"`
	Ended     int            `json:"ended"`
	CharIndex int            `json:"char_index"`
	Msg       string         `json:"msg,nocopy"`
	Logs      map[string]any `json:"logs"`
	Ordering  map[string]int `json:"ordering"`
	counter   int
}

//easyjson:json
type EventArr []*LogEvent

func (e *LogEvent) Write(key string, value any) Event {
	e.Logs[key] = value
	e.Ordering[key] = e.counter
	e.counter++

	return e
}

func (e *LogEvent) WriteBuildMsg(keysAndValues ...any) Event {
	// should be even number
	var key string
	var ok bool
	for i := 0; i < len(keysAndValues); i++ {
		key, ok = keysAndValues[i].(string)
		if !ok {
			log.Panicf("invalid key %v, expected type to be string", keysAndValues[i].(string))
		}
		// make sure there's a corresponding val
		i++
		if i == len(keysAndValues) {
			log.Panicf("expected an associated value after key %v, got nothing", key)
		}
		// e.Logs = append(e.Logs, keyVal{
		// 	Key: key,
		// 	Val: keysAndValues[i],
		// })
		e.Logs[key] = keysAndValues[i]
		e.Ordering[key] = e.counter
		e.counter++
	}
	return e
}

func (e *LogEvent) SetEnded(end int) Event {
	e.Ended = end
	return e
}

func (e *LogEvent) LogSource() Source { return e.Event }
func (e *LogEvent) StartFrame() int   { return e.Frame }
func (e *LogEvent) Src() int          { return e.CharIndex }

type Ctrl struct {
	Observe func(raw, actor int, channel, name string)
	// keep it in an array so we can keep track order it occured
	// events []*Event
	events map[int]*LogEvent
	count  int
	f      *int
}

func New(f *int, size int) Logger {
	ctrl := &Ctrl{
		events: make(map[int]*LogEvent),
		f:      f,
	}
	return ctrl
}

// RecordedCount is a read-only boundary in the same order as Dump.
// It lets the lab distinguish energy received before a cast from spending
// or refunds logged later on that very frame.
func (c *Ctrl) RecordedCount() int { return len(c.events) }

func (c *Ctrl) Dump() ([]byte, error) {
	return easyjson.Marshal(c.Recorded())
}

// Recorded returns the non-drained events in insertion order. The entries
// are read-only and may be encoded concurrently once the simulation ends.
func (c *Ctrl) Recorded() EventArr {
	r := make(EventArr, 0, c.count)
	for i := 0; i < c.count; i++ {
		v, ok := c.events[i]
		if ok {
			r = append(r, v)
		}
	}
	return r
}

func (c *Ctrl) NewEventBuildMsg(typ Source, srcChar int, msg ...string) Event {
	if len(msg) == 0 {
		panic("no msg provided")
	}
	var sb strings.Builder
	for _, v := range msg {
		sb.WriteString(v)
	}
	return c.NewEvent(sb.String(), typ, srcChar)
}

func (c *Ctrl) NewEvent(msg string, typ Source, srcChar int) Event {
	e := &LogEvent{
		Msg:       msg,
		Frame:     *c.f,
		Ended:     *c.f,
		Event:     typ,
		CharIndex: srcChar,
		Logs:      make(map[string]any), //+5 from default just in case we need to add in more keys
		Ordering:  make(map[string]int),
	}
	// c.events = append(c.events, e)
	c.events[c.count] = e
	c.count++
	if c.Observe != nil {
		c.Observe(c.count, srcChar, typ.String(), msg)
	}
	return e
}

// DrainFrame releases live telemetry at a complete frame boundary. Outstanding
// events can still receive SetEnded from their own retained event handles.
func (c *Ctrl) DrainFrame(start int, visit func(*LogEvent)) int {
	for i := start; i < c.count; i++ {
		if e := c.events[i]; e != nil {
			visit(e)
			delete(c.events, i)
		}
	}
	return c.count
}

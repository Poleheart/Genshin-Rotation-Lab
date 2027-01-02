// RotationLab extension. AGPL-3.0-or-later.
package worker

import (
	"context"
	"fmt"
	"runtime"
	"sync"
)

// Width never launches idle workers for a single sample. Respect a smaller CPU
// budget inherited from the desktop or from an outer video resampling pool.
func Width(requested, count int) int {
	return max(1, min(requested, count, runtime.GOMAXPROCS(0), 32))
}

// Ordered runs only compute concurrently. The producer owns the seed stream
// and the consumer owns the aggregators. One buffered slot per outstanding
// index bounds retained results even if sample zero happens to finish last.
func Ordered[J, T any](ctx context.Context, count, requested int, prepare func(int) J, compute func(int, J) (T, error), consume func(*T)) error {
	if count < 1 || requested < 1 {
		return fmt.Errorf("iterations and workers must be positive")
	}
	width := Width(requested, count)
	if width == 1 {
		for i := range count {
			if err := ctx.Err(); err != nil {
				return err
			}
			v, err := compute(i, prepare(i))
			if err != nil {
				return err
			}
			if err := ctx.Err(); err != nil {
				return err
			}
			consume(&v)
		}
		return nil
	}

	type task struct {
		i   int
		job J
	}
	type reply struct {
		value T
		err   error
	}
	window := min(count, 2*width)
	queue := make(chan task, window)
	out := make([]chan reply, window)
	for i := range out {
		out[i] = make(chan reply, 1)
	}
	work, cancel := context.WithCancel(ctx)
	var pool sync.WaitGroup
	for range width {
		pool.Go(func() {
			for t := range queue {
				if work.Err() != nil {
					return
				}
				v, err := compute(t.i, t.job)
				// A slot is reissued only after its previous value was read.
				// Sending never blocks, including on error or cancellation.
				out[t.i%window] <- reply{v, err}
			}
		})
	}
	defer func() {
		cancel()
		close(queue)
		pool.Wait()
	}()
	next := 0
	for i := range count {
		for next < count && next-i < window {
			if err := ctx.Err(); err != nil {
				return err
			}
			queue <- task{next, prepare(next)}
			next++
		}
		select {
		case <-ctx.Done():
			return ctx.Err()
		case r := <-out[i%window]:
			if err := ctx.Err(); err != nil {
				return err
			}
			if r.err != nil {
				return r.err
			}
			consume(&r.value)
		}
	}
	return nil
}

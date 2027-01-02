package worker

import (
	"github.com/genshinsim/gcsim/pkg/core/info"
	"github.com/genshinsim/gcsim/pkg/gcs/ast"
	"github.com/genshinsim/gcsim/pkg/gcs/eval"
	"github.com/genshinsim/gcsim/pkg/simulation"
	"github.com/genshinsim/gcsim/pkg/stats"
)

type Pool struct {
	respCh  chan stats.Result
	errCh   chan error
	QueueCh chan Job
	StopCh  chan bool
}

type Job struct {
	File    *ast.File
	Cfg     *info.ActionList
	Actions ast.Node
	Seed    int64
}

// New creates a new Pool. Jobs can be sent to new pool by sending to p.QueueCh
// Closing p.StopCh will cause the pool to stop executing any queued jobs and currently working
// workers will no longer send back responses
func New(maxWorker int, respCh chan stats.Result, errCh chan error) *Pool {
	p := &Pool{
		respCh:  respCh,
		errCh:   errCh,
		QueueCh: make(chan Job),
		StopCh:  make(chan bool),
	}
	// create workers
	for range maxWorker {
		go p.worker()
	}
	return p
}

// Simulation builds a fresh core and evaluator from the job's private copies.
func (job Job) Simulation() (*simulation.Simulation, error) {
	c, err := simulation.NewCore(job.Seed, false, job.Cfg)
	if err != nil {
		return nil, err
	}
	ev, err := eval.NewEvaluator(job.File, job.Actions, c)
	if err != nil {
		return nil, err
	}
	return simulation.New(job.Cfg, ev, c)
}

func (p *Pool) worker() {
	for {
		select {
		case job := <-p.QueueCh:
			s, err := job.Simulation()
			if err != nil {
				p.errCh <- err
				break
			}
			res, err := s.Run()
			if err != nil {
				p.errCh <- err
				break
			}
			p.respCh <- res

		case _, ok := <-p.StopCh:
			if !ok {
				// stopping
				return
			}
		}
	}
}

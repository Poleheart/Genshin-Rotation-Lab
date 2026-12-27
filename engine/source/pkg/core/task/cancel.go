package task

// Schedule permits lifetime owners to remove a pending callback. The normal
// Add/Run path has no lookup cost. Dropping a task must not reorder callbacks
// with the same deadline, so use the original sequence number and heap order.
func (s *Handler) Schedule(f func(), delay int) func() bool {
	id := s.counter
	s.Add(f, delay)
	return func() bool { return s.removeID(id) }
}

// ReserveSeries keeps one insertion position across successive deadlines.
// It matches a fixed series queued at creation without allocating the whole
// series up front. Replacing a pending call invalidates its cancel handle.
func (s *Handler) ReserveSeries() func(func(), int) func() bool {
	id := s.counter
	s.counter++
	var current uint64
	live := false
	return func(f func(), delay int) func() bool {
		if live {
			s.removeID(id)
		}
		current++
		ticket := current
		live = true
		s.enqueue(func() { live = false; f() }, delay, id)
		return func() bool {
			if !live || current != ticket {
				return false
			}
			live = false
			return s.removeID(id)
		}
	}
}
func (s *Handler) removeID(id int) bool {
	h := *s.tasks
	for i, t := range h {
		if t.id != id {
			continue
		}
		n := len(h) - 1
		last := h[n]
		h[n] = task{}
		h = h[:n]
		if i < n {
			// Move the last entry to the hole and restore the heap in one direction.
			for i > 0 && last.less(&h[(i-1)/2]) {
				h[i] = h[(i-1)/2]
				i = (i - 1) / 2
			}
			for j := 2*i + 1; j < n; j = 2*i + 1 {
				if j+1 < n && h[j+1].less(&h[j]) {
					j++
				}
				if !h[j].less(&last) {
					break
				}
				h[i] = h[j]
				i = j
			}
			h[i] = last
		}
		*s.tasks = h
		s.updateNext()
		return true
	}
	return false
}

// Track is Schedule with a read-only deadline. The lookup is deferred until
// inspection because hitlag may have shifted a pending character task.
func (s *Handler) Track(f func(), delay int) (cancel func() bool, due func() int) {
	id := s.counter
	return s.Schedule(f, delay), func() int {
		for _, t := range *s.tasks {
			if t.id == id {
				return t.executeBy
			}
		}
		return *s.f
	}
}

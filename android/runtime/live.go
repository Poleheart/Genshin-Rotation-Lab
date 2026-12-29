// Local deterministic checkpoints. Each trip replays the accepted input list
// through the same live driver as the desktop. There is no persistent daemon.
package main

import (
	"bufio"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"os"
)

func liveTrial() error {
	var batch struct {
		Seed     uint32
		Compact  bool
		Requests []liveRequest
	}
	decoder := json.NewDecoder(os.Stdin)
	decoder.DisallowUnknownFields()
	if err := decoder.Decode(&batch); err != nil {
		return err
	}
	if batch.Seed == 0 || len(batch.Requests) > 600 {
		return errors.New("请先设置固定种子，每次试演最多保留 600 个停点")
	}

	// The driver's current frame, sequence and id are authoritative. This
	// also covers early stops from rejected inputs and expiring target locks.
	const session = "mobile"
	commands, send := io.Pipe()
	replies, out := io.Pipe()
	done := make(chan struct{})
	go func() {
		defer close(done)
		err := labLive(config, uint64(batch.Seed), session, commands, out)
		commands.CloseWithError(err)
		out.CloseWithError(err)
	}()
	defer func() {
		send.Close()
		replies.Close()
		<-done
	}()
	reader := bufio.NewReader(replies)
	var written int
	for i := 0; ; i++ {
		line, err := reader.ReadBytes('\n')
		if err != nil {
			return err
		}
		var boundary struct {
			ID, Error  string
			Seq, Frame int
			End        bool
		}
		if err = json.Unmarshal(line, &boundary); err != nil {
			return err
		}
		if boundary.Error != "" {
			return fmt.Errorf("第 %d 次推进失败：%s", i, boundary.Error)
		}
		if boundary.ID != session || boundary.Seq != i {
			return errors.New("试演停点顺序不一致，请重新开始")
		}
		last := i == len(batch.Requests)
		if !batch.Compact || last {
			written += len(line)
			if written > 48<<20 {
				return errors.New("试演数据过多，请减少停点或缩短推进帧数")
			}
			if _, err = os.Stdout.Write(line); err != nil {
				return err
			}
		}
		if last {
			return nil
		}
		if boundary.End {
			return fmt.Errorf("试演已在 F%d 结束", boundary.Frame)
		}
		next := batch.Requests[i]
		if next.Until == "cancel" {
			return errors.New("停止试演请使用取消按钮")
		}
		next.ID, next.Seq, next.From = session, i+1, boundary.Frame
		payload, err := json.Marshal(next)
		if err != nil {
			return err
		}
		if len(payload) > (4<<20)-2 {
			return errors.New("试演的单次输入过长")
		}
		if _, err = send.Write(append(payload, '\n')); err != nil {
			return err
		}
	}
}

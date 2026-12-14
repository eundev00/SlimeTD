using System;
using System.Collections.Generic;
using SlimeTD.Battle.Hunters;
using SlimeTD.Battle.Maps;
using SlimeTD.Battle.Skills;

namespace SlimeTD.Battle
{
    /// <summary>웨이브 일정, 슬라임 스폰·이동·도착.</summary>
    public sealed partial class BattleLogic
    {
        /// <summary>도착 처리: 라이프를 깎고, 0이면 패배.</summary>
        private void Arrive(SlimeState slime)
        {
            State.Life = slime.Data.InstantGameOver ? 0 : Math.Max(0, State.Life - slime.Data.LifeCost);
            _events.Add(new BattleEvent(BattleEventType.SlimeReachedEnd, State.Tick, slime.Wave, slime.Id, State.Life));
            // TODO(임시 테스트): 라이프가 0이 되어도 패배하지 않게 막아 둠 (2026-12-02 사용자 요청). 테스트 끝나면 되돌린다
            // if (State.Life <= 0)
            // {
            //     State.Result = BattleResult.Defeat;
            //     _events.Add(new BattleEvent(BattleEventType.Defeat, State.Tick, State.CurrentWave));
            // }
        }

        /// <summary>
        /// 이동 1틱: 움직임을 막는 능력(기절)이 걸려 있으면 움직이지 않고, 아니면 속도 × 이동속도 비율(감속)만큼 간다.
        /// 걸린 능력은 끝나는 틱까지 적용된다 (그 틱의 끝에 TickEffects가 푼다).
        /// </summary>
        private void MoveSlimes()
        {
            for (int i = 0; i < _slimes.Count; i++)
            {
                SlimeState slime = _slimes[i];
                if (slime.IsMovementBlocked)
                    continue;
                long pathLength = _paths[slime.PathIndex].Length;
                if (slime.Distance < pathLength)
                {
                    slime.Distance += slime.SpeedRatio == Fixed.Unit
                        ? slime.Data.SpeedPerTick
                        : slime.Data.SpeedPerTick * slime.SpeedRatio / Fixed.Unit;
                    if (slime.Distance < pathLength)
                        continue;
                }


                _slimes.RemoveAt(i);
                i--;
                Arrive(slime);
                // 클라이언트처럼 패배 뒤에는 아무것도 처리하지 않는다 (같은 틱에 도착한 나머지도 무시)
                if (!State.IsPlaying)
                    return;
            }
        }

        private void RunSchedule()
        {
            while (_scheduleIndex < _schedule.Count && _schedule[_scheduleIndex].Tick <= State.Tick)
            {
                ScheduleEntry entry = _schedule[_scheduleIndex++];
                switch (entry.Kind)
                {
                    case ScheduleKind.WaveStart:
                        State.CurrentWave = entry.Wave;
                        _events.Add(new BattleEvent(BattleEventType.WaveStarted, State.Tick, entry.Wave,
                            value: SpawnOnEveryPath ? entry.Count * _paths.Count : entry.Count));
                        break;
                    case ScheduleKind.Spawn:
                        Spawn(entry);
                        break;
                    case ScheduleKind.WaveSpawnFinished:
                        _events.Add(new BattleEvent(BattleEventType.WaveSpawnFinished, State.Tick, entry.Wave));
                        if (entry.Wave == _clearWave)
                            _lastWaveSpawnFinished = true;
                        break;
                }
            }
        }

        private void Spawn(ScheduleEntry entry)
        {
            if (SpawnOnEveryPath)
            {
                // 협동: 입구마다 한 마리씩 (입구 순서대로 번호를 붙인다)
                for (int path = 0; path < _paths.Count; path++)
                    SpawnOn(entry, path);
                return;
            }
            // 싱글: 입구가 여럿이면 소환 순서대로 번갈아 보낸다 (클라이언트 WaveSpawner와 같다)
            SpawnOn(entry, _spawnCount % _paths.Count);
        }

        private void SpawnOn(ScheduleEntry entry, int pathIndex)
        {
            _spawnCount++;
            int health = _stage.HealthAt(entry.Slime!, entry.Wave);
            var slime = new SlimeState(_spawnCount, entry.Slime!, entry.Wave, pathIndex, health, State.Tick, State);
            _slimes.Add(slime);
            _events.Add(new BattleEvent(BattleEventType.SlimeSpawned, State.Tick, entry.Wave, slime.Id, health));
        }

        /// <summary>웨이브 일정은 전투 상태와 무관하게 미리 정해진다 (마지막 웨이브 클리어 대기만 상태를 본다).</summary>
        private void BuildSchedule()
        {
            int interWave = Fixed.SecondsToTicks(_stage.InterWaveDelay);
            int interval = Fixed.SecondsToTicks(_stage.SpawnInterval);
            int tick = 0;
            bool anyWave = false;

            for (int w = 0; w < _stage.Waves.Count; w++)
            {
                int wave = w + 1;
                IReadOnlyList<WaveGroupData> groups = _stage.Waves[w];
                int count = 0;
                foreach (WaveGroupData g in groups)
                    count += g.Count;
                if (count == 0)
                    continue;

                anyWave = true;
                _clearWave = wave;
                tick += interWave;
                _schedule.Add(new ScheduleEntry(ScheduleKind.WaveStart, tick, wave, null, count));
                foreach (WaveGroupData g in groups)
                {
                    for (int i = 0; i < g.Count; i++)
                    {
                        if (i == 0)
                            tick += Fixed.SecondsToTicks(g.Delay);
                        _schedule.Add(new ScheduleEntry(ScheduleKind.Spawn, tick, wave, g.Slime, 0));
                        tick += interval;
                    }
                }
                _schedule.Add(new ScheduleEntry(ScheduleKind.WaveSpawnFinished, tick, wave, null, count));
            }

            if (!anyWave)
                throw new ArgumentException($"스테이지 {_stage.StageId}: 슬라임이 나오는 웨이브가 없습니다");

            // 첫 일정이 0틱이면 Step 전에 처리할 수 없으므로 1틱으로 민다 (대기가 0인 설정에서만 생긴다)
            for (int i = 0; i < _schedule.Count && _schedule[i].Tick < 1; i++)
                _schedule[i] = _schedule[i].WithTick(1);
        }

        private enum ScheduleKind
        {
            WaveStart,
            Spawn,
            WaveSpawnFinished,
        }

        private readonly struct ScheduleEntry
        {
            public ScheduleEntry(ScheduleKind kind, int tick, int wave, SlimeData? slime, int count)
            {
                Kind = kind;
                Tick = tick;
                Wave = wave;
                Slime = slime;
                Count = count;
            }

            public ScheduleKind Kind { get; }
            public int Tick { get; }
            public int Wave { get; }
            public SlimeData? Slime { get; }
            public int Count { get; }

            public ScheduleEntry WithTick(int tick) => new ScheduleEntry(Kind, tick, Wave, Slime, Count);
        }
    }
}

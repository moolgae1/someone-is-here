using System;
using UnityEngine;
using static HouseParty.Guest;

namespace HouseParty
{
    public sealed partial class PartySimulationManager
    {
        public void SetColdWind(bool on)
        {
            if (State.Ended || State.Wind == on) return;
            State.Wind = on;
            if (on)
            {
                State.ColdSince = Now;
                State.Shivered = false;
            }
            else State.WarmSince = Now;
            Reactions();
        }

        public void SkipSong()
        {
            if (!CanSkip) return;
            State.FastSongsLeft--;
            State.FastUntil = Now + 3;
            State.Toasted = State.Danced = false;
            Music();
        }

        public void SetSpeakerOff(bool off)
        {
            if (State.Ended || !off || State.SpeakerOff) return;
            State.FastUntil = 0;
            State.SpeakerOff = true;
            Music();
        }

        public void StrengthenPunch()
        {
            if (CanStrengthen) State.BottleUsed = State.StrongPunch = true;
        }

        public void SetNeon(bool on)
        {
            if (!on || !CanNeon) return;
            State.NeonAt = Now;
            Photo();
        }

        public void SwapBoard(int a, int b)
        {
            if (State.Ended || a == b || (uint)a >= 6 || (uint)b >= 6) return;
            var order = State.Order;
            (order[a], order[b]) = (order[b], order[a]);
            Pulse(Max, "M12");
        }

        public void RollBall()
        {
            if (!CanRoll) return;
            State.Ball = State.BackDoorOpen ? BallState.Lost : BallState.Bouncing;
            State.Forks |= ForkId.F08;
            if (State.Ball == BallState.Bouncing) State.RoundAt += 2;
            else State.Invited.Remove(Max);
            rollStart = TimeInMinutes;
            Reactions();
        }

        void UpdateBall()
        {
            if (State.Ball == BallState.Table) return;
            float elapsed = (float)(TimeInMinutes - rollStart);
            Vector3 door = map.BackDoor.position;
            if (State.Ball == BallState.Lost)
            {
                map.PingPongBall.position = Vector3.Lerp(ballOrigin, door + Vector3.right * .6f, elapsed);
                if (elapsed >= 1) map.PingPongBall.gameObject.SetActive(false);
            }
            else map.PingPongBall.position = Vector3.Lerp(ballOrigin, door, 1 - Mathf.Abs(1 - elapsed));
        }

        void RestoreBall()
        {
            State.Ball = BallState.Table;
            State.Crossing = false;
            map.PingPongBall.position = ballOrigin;
            map.PingPongBall.gameObject.SetActive(true);
        }

        public void BuzzPhone()
        {
            if (!CanBuzz) return;
            State.BuzzUntil = Now + 2;
            var noah = this[Noah];
            if (noah.ActionId is "N01" or "N02" or "N30" && noah.Floor == 1 &&
                (noah.Position - (Vector2)map.Sofa.position).sqrMagnitude <= 3)
                Speak(Noah, "이거 위에서 잔다는 애 폰 아냐?");
            else if (!State.Asleep) Pulse(Jamie, "J64");
            CheckPhone();
        }

        public void SetRecordPlaying(bool on)
        {
            if (State.Ended || State.Record == on) return;
            State.Record = on;
            Music();
        }

        public void ShakeCloset()
        {
            if (!CanShake) return;
            State.ShakeAt = Now;
            shakeTime = Time.time;
            sound.PlayOneShot(rattle);
            if (!State.Listening) return;
            State.ListenUntil = 0;
            if (ClosetGuarded) Block(Jess, true);
            else Begin(Jess, "S63");
        }

        public void ToggleBackDoor()
        {
            if (!State.Ended) State.BackDoorOpen = !State.BackDoorOpen;
        }

        public void ReturnBall()
        {
            if (!CanRecover) return;
            RestoreBall();
            State.RoundAt = Math.Max(State.RoundAt, Now + 3);
            this[Max].Select(PartyActions.Get("M30"));
            this[Max].NeedsSeat = true;
            ActionStarted?.Invoke(this[Max], "M30");
            Idle();
        }

        public string HoodieStatus => State.Hoodie switch
        {
            HoodieOwner.Noah => "노아", HoodieOwner.Jamie => "제이미", _ => "소파"
        };
        public string PunchStatus => (State.StrongPunch ? "독함" : "보통") + " · " +
            (this[Jamie].RootId == "J10" ? "정각 음료 준비 중" :
            State.CocktailAt < PartyState.Midnight && !State.Asleep ? PartyState.TimeOf(State.CocktailAt) : "남은 음료 없음");
    }
}

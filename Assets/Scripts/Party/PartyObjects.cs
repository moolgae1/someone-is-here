using System;
using UnityEngine;
using static HouseParty.Guest;

namespace HouseParty
{
    public sealed partial class PartySimulationManager
    {
        public void SkipSong()
        {
            if (!CanSkip) return;
            State.FastSongsLeft--;
            State.FastUntil = Now + PartyState.Rules.FastSongMinutes;
            State.Toasted = State.Danced = false;
            Music();
        }

        public void StrengthenPunch()
        {
            if (!CanStrengthen) return;
            State.BottleUsed = State.StrongPunch = true;
            Sfx("bottle_pour", 1);
        }

        public void SetNeon(bool on)
        {
            if (!on || !CanNeon) return;
            State.NeonAt = Now;
            Sfx("neon_on", 1);
            Photo();
        }

        public void SwapBoard(int a, int b)
        {
            if (State.Ended || a == b || (uint)a >= 6 || (uint)b >= 6) return;
            var order = State.Order;
            (order[a], order[b]) = (order[b], order[a]);
            Pulse(Max, "M12");
        }

        double landingTime, gapTime, legStart, legEnd;
        float LegProgress => (float)Math.Clamp((fraction - legStart) / (legEnd - legStart), 0, 1);

        // O20: the cup on the floor can be tipped at any time. Someone wipes it up and sets it back.
        public void SpillCup()
        {
            if (!CanSpill) return;
            State.CupSpilt = true;
            Sfx("beerpong_plop", 1);
            if (State.Headphones != HeadphoneState.Table)
            {
                Notice("컵이 쏟아졌다.");
                return;
            }
            // L13: Noah's headphones lie beside it during his match. He grabs them, soaked,
            // and leaves the match to dry them at the bar.
            State.Headphones = HeadphoneState.Carried;
            Begin(Noah, "N22");
        }

        // O23: the picture breaks up for a few minutes unless someone on the sofa fixes it.
        public bool CanGlitch => !State.Ended && State.TvOn && !State.TvStatic;
        public void GlitchTv()
        {
            if (!CanGlitch) return;
            State.TvStaticUntil = Now + PartyState.Rules.TvStaticMinutes;
            Notice("TV 화면이 지직거린다.");
            Sfx("neon_on", 1, .6f); // click and crackle
            TvReactions();
        }

        public void RollBall()
        {
            if (!CanRoll) return;
            State.Rolled = true;
            State.RoundAt += PartyState.Rules.BounceDelay;
            State.Ball = BallState.Falling;
            Sfx("pingpong_bounces", 1);
            rollStart = TimeInMinutes;
            landingTime = rollStart + (1 - fraction) * .30;
            gapTime = rollStart + (1 - fraction) * .55;
            Notice($"경기 +{PartyState.Rules.BounceDelay}분  ,   {State.Schedule}");
            Reactions();
        }

        // Split simulation skips and real frames at contact, pickup and release. Routes may
        // change speed at every boundary, even when the player acted just before a whole minute.
        double NextStep
        {
            get
            {
                double end = Now + 1;
                if (State.Ball == BallState.Falling) end = landingTime;
                else if (State.Ball == BallState.Rolling) end = gapTime;
                else if (this[Max].ActionId == "M14") end = Now + legEnd;
                return Math.Max(1e-10, end - TimeInMinutes);
            }
        }

        // M14 lasts one story minute. Split it at the pull and the walk back so even
        // a time skip takes the same walkable route and never moves the ball ahead of Max.
        void RetrievalLeg(RetrievalStep step, double end, Place destination = Place.Here)
        {
            State.Retrieval = step;
            legStart = fraction;
            legEnd = end;
            if (destination != Place.Here) Move(this[Max], destination, end);
        }

        void StartRetrieval() => RetrievalLeg(RetrievalStep.Pull, .35);

        void NextRetrievalLeg()
        {
            switch (State.Retrieval)
            {
                case RetrievalStep.Pull:
                    State.Ball = BallState.Carried;
                    RetrievalLeg(RetrievalStep.ToTable, .85, Place.TableEdge);
                    break;
                case RetrievalStep.ToTable:
                    State.Ball = BallState.Placing;
                    RetrievalLeg(RetrievalStep.Place, 1);
                    break;
            }
        }

        void UpdateBall()
        {
            if (State.Ball == BallState.Table) return;
            var max = this[Max];
            var ball = map.PingPongBall;
            var gap = map.FridgeGap;
            var floor = new Vector3(ballOrigin.x + 2.85f, ballOrigin.y + .53f, ballOrigin.z);
            if (State.Ball == BallState.Falling)
            {
                float t = (float)((TimeInMinutes - rollStart) / (landingTime - rollStart));
                ball.position = Vector3.Lerp(ballOrigin, floor, t) + new Vector3(0, 2.25f*t*(1-t), 0);
                if (TimeInMinutes + 1e-9 < landingTime) return;
                State.Ball = BallState.Rolling;
                if (max.ActionId == "M11") Move(max, Place.Fridge);
            }
            if (State.Ball == BallState.Rolling)
            {
                float t = (float)((TimeInMinutes - landingTime) / (gapTime - landingTime));
                ball.position = Vector3.Lerp(floor, gap, t);
                if (TimeInMinutes + 1e-9 < gapTime) return;
                State.Ball = BallState.UnderFridge;
                if (max.ActionId == "M11") Speak(Max, max.Action.Line);
            }
            if (max.ActionId != "M14") return;
            var hand = max.transform.position + new Vector3(-.37f, .11f, 0);
            if (State.Retrieval == RetrievalStep.Pull)
                ball.position = Vector3.Lerp(gap, hand, LegProgress);
            else if (State.Ball == BallState.Carried)
                ball.position = hand;
            else if (State.Ball == BallState.Placing)
            {
                float u = LegProgress;
                ball.position = Vector3.Lerp(hand, ballOrigin, u) + new Vector3(0, .68f*u*(1-u), 0);
            }
            if (fraction >= legEnd - 1e-9) NextRetrievalLeg();
        }

        void RestoreBall()
        {
            State.Ball = BallState.Table;
            State.RoundAt = Math.Max(Now, State.RoundAt);
            map.PingPongBall.position = ballOrigin;
            State.Retrieval = RetrievalStep.None;
            Speak(Max, PartyActions.Get("M14").Line);
        }

        public void BuzzPhone()
        {
            if (!CanBuzz) return;
            State.BuzzUntil = Now + PartyState.Rules.BuzzMinutes;
            Sfx("phone_vibrate_ring", 1);
            var noah = this[Noah];
            if (noah.ActionId is "N01" or "N02" or "N30" && noah.Floor == 1 &&
                (noah.Position - (Vector2)map.Sofa.position).sqrMagnitude <= 3)
                Speak(Noah, PartyActions.Get("N01").Line);
            else if (!State.Asleep) Pulse(Jamie, "J64");
            CheckPhone();
        }

        public void SetRecordPlaying(bool on)
        {
            if (State.Ended || State.Record == on) return;
            State.Record = on;
            if (on) Sfx("record_needle", 2);
            Music();
        }

        public void ShakeCloset()
        {
            if (!CanShake) return;
            State.ShakeAt = Now;
            shakeTime = Time.time;
            // The door rattles twice. The second knock is played from UpdateProps.
            shakeAgain = Sfx("wardrobe_shake", 2);
            if (!shakeAgain) sound.PlayOneShot(rattle);
            if (!State.Listening) return;
            State.ListenUntil = 0;
            if (ClosetGuarded) Block(Jess, true);
            else Begin(Jess, PartyActions.Data.Route(Jess).Open);
        }

        public string HoodieStatus => State.Hoodie switch
        {
            HoodieState.Noah => "노아가 입고 있다", HoodieState.Jamie => "제이미가 입고 있다",
            HoodieState.Cover => "잠든 제이미가 덮고 있다", _ => "소파 오른쪽, 먼저 집는 사람이 밤새 입는다"
        };
        public string WindowStatus => !State.WindowOpen
            ? (State.NoahClosedWindow ? "노아가 닫았다. 맥스는 다시 열지 않는다" : "닫힘, 맥스가 더워지면 연다")
            : State.MaxGuardsWindow ? "열림, 더운 맥스가 못 닫게 한다" : "열림, 노아가 추우면 닫는다";
        public string FanStatus => !State.Wind ? "벽 쪽, 제스가 춤춘 뒤에 튼다"
            : State.JessGuardsFan ? $"소파 쪽, 제스가 {State.JessHotUntil - Now}분 더 못 끄게 한다" : "소파 쪽, 노아가 추우면 끈다";
        public string BlanketStatus => State.HasBlanket ? "노아가 두르고 있다" : "2층 복도 수납장";
        public string TvStatus => !State.TvOn ? "꺼져 있다" : State.TvStatic ? "지직거리는 중" : "방송이 나오고 있다";
        public string HeadphoneStatus => State.Headphones switch
        {
            HeadphoneState.Table => "빨간 컵 옆에 놓여 있다", HeadphoneState.Carried => "젖었다. 노아가 말리러 들고 간다",
            HeadphoneState.Drying => "바에서 말리는 중, 노아가 말을 듣는다",
            _ => "노아가 쓰고 있다, 말이 안 들린다"
        };
        public string PunchStatus => (State.StrongPunch ? "독함" : "보통") + ", " +
            (this[Jamie].RootId == "J10" ? "정각 음료 준비 중" :
            State.CocktailAt < PartyState.Midnight && !State.Asleep ? PartyState.TimeOf(State.CocktailAt) : "남은 음료 없음");
    }
}

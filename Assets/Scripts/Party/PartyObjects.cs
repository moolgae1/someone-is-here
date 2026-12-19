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
            TurnFan(on);
            ReactToWeather();
        }

        void TurnFan(bool on)
        {
            State.Wind = on;
            State.ColdMinutes = 0;
            State.Shivered = State.MistookWind = false;
            if (!on) State.WarmSince = Now;
        }

        void CloseWindow()
        {
            State.WindowOpen = State.MistookWind = State.CheckWindow = false;
            State.WarmSince = Now;
            if (this[Noah].ActionId == "N19") this[Noah].ClearAction();
        }

        public void ToggleWindow()
        {
            if (State.Ended) return;
            if (State.WindowOpen)
            {
                CloseWindow();
                return;
            }
            State.WindowOpen = true;
            var n = this[Noah];
            if (!NearSofa || n.ActionId == "N15") return;
            if (Exposed)
            {
                State.MistookWind = true;
                Pulse(Noah, "N17", priority: 2);
                ReactToWeather();
            }
            else if (!State.Wind && State.Blanket != BlanketState.Worn)
            {
                State.CheckWindow = true;
                ReactToWeather();
            }
        }

        public void SkipSong()
        {
            if (!CanSkip) return;
            State.FastSongsLeft--;
            State.FastUntil = Now + PartyState.Rules.FastSongMinutes;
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

        double landingTime, gapTime;

        public void RollBall()
        {
            if (!CanRoll) return;
            State.Rolled = true;
            State.RoundAt += PartyState.Rules.BounceDelay;
            State.Ball = BallState.Falling;
            rollStart = TimeInMinutes;
            landingTime = rollStart + (1 - fraction) * .30;
            gapTime = rollStart + (1 - fraction) * .55;
            Notice($"경기 +{PartyState.Rules.BounceDelay}분   ·   {State.Schedule}");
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
                else if (this[Max].ActionId == "M14")
                {
                    if (State.Ball == BallState.UnderFridge) end = Now + .34;
                    else if (State.Ball == BallState.Carried) end = Now + .85;
                }
                return Math.Max(1e-10, end - TimeInMinutes);
            }
        }

        void StartRetrieval()
        {
            State.HangerInUse = !State.SpareHanger;
            Begin(Max, "M14", line: "");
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
            if (State.Ball == BallState.UnderFridge)
            {
                ball.position = Vector3.Lerp(gap, hand, (float)((fraction - .26) / .08));
                if (fraction < .34 - 1e-9) return;
                State.Ball = BallState.Carried;
                Move(max, Place.TableEdge);
                max.Travel(TimeInMinutes, Now + .85);
            }
            if (State.Ball == BallState.Carried)
            {
                ball.position = hand;
                if (fraction < .85 - 1e-9) return;
                State.Ball = BallState.Placing;
            }
            float u = (float)((fraction - .85) / .15);
            ball.position = Vector3.Lerp(hand, ballOrigin, u) + new Vector3(0, .68f*u*(1-u), 0);
        }

        void RestoreBall()
        {
            State.Ball = BallState.Table;
            State.RoundAt = Math.Max(Now, State.RoundAt);
            map.PingPongBall.position = ballOrigin;
            State.HangerInUse = false;
            Speak(Max, PartyActions.Get("M14").Line);
            if (this[Noah].ActionId == "N14")
            {
                this[Noah].ClearAction();
                HangHoodie();
            }
        }

        public void BuzzPhone()
        {
            if (!CanBuzz) return;
            State.BuzzUntil = Now + PartyState.Rules.BuzzMinutes;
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
            else Begin(Jess, PartyActions.Data.Route(Jess).Open);
        }

        public string HoodieStatus => State.Hoodie switch
        {
            HoodieState.Noah => "노아가 입고 있다", HoodieState.Jamie => "제이미가 입고 있다",
            HoodieState.Held => "노아가 들고 있다", HoodieState.Hanger => "옷걸이에 걸려 있다",
            HoodieState.Cover => "제이미에게 덮여 있다", _ => "소파 오른쪽"
        };
        public string HangerStatus => (State.HangerInUse ? "맥스가 사용 중" :
            State.Hoodie == HoodieState.Hanger ? "후드집업이 걸려 있다" : "비어 있다") +
            (State.SpareHanger ? " · 예비 옷걸이 있음" : "");
        public string BlanketStatus => State.Blanket switch
        {
            BlanketState.Worn => "노아가 두르고 있다", BlanketState.Folded => "소파 왼쪽에 접혀 있다", _ => "2층"
        };
        public string PunchStatus => (State.StrongPunch ? "독함" : "보통") + " · " +
            (this[Jamie].RootId == "J10" ? "정각 음료 준비 중" :
            State.CocktailAt < PartyState.Midnight && !State.Asleep ? PartyState.TimeOf(State.CocktailAt) : "남은 음료 없음");
    }
}

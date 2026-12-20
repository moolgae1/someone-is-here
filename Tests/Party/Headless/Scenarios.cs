using System;
using HouseParty;
using static HouseParty.Guest;
static class Scenarios
{
    public static void Run(Action<string, Action, bool> Test, Action<int> At, Action<bool, string> Assert, Func<string, int> Find, PartySimulationManager m)
    {
        var s = (Func<PartyState>)(() => m.State);
        Test("01 무개입", () => { At(2359); Assert(!m.State.Ended, "no ending"); }, false);
        Test("02 E1 제이미", () =>
        {
            At(2113); m.SkipSong();
            At(2126); m.StrengthenPunch();
            At(2253); m.BuzzPhone();
            At(2309); Assert(s().Hoodie == HoodieState.Noah && s().Stained, "noah wears hoodie, jamie stained");
            At(2310); m.SetNeon(true);
            At(2320);
            Assert(s().Ending == EndingId.E1, "E1");
        }, false);
        Test("03 E2 맥스", () =>
        {
            At(2106); m.RollBall();
            At(2139); m.SkipSong();
            At(2251); m.SkipSong();
            At(2309); m.RollBall();
            At(2325); Assert(s().NoahClosedWindow && s().Heat >= 7, "noah closed, max overheating");
            At(2328); m.BuzzPhone();
            At(2350);
            Assert(s().Ending == EndingId.E2, "E2");
        }, false);
        Test("04 E3 제스", () =>
        {
            At(2140); m.StrengthenPunch();
            At(2215); m.SetRecordPlaying(true);
            At(2226); m.SkipSong();
            At(2236); m.SkipSong();
            At(2240); m.BuzzPhone();
            At(2246); m.ShakeCloset();
            At(2255);
            Assert(s().Ending == EndingId.E3, "E3");
        }, false);
        Test("05 E4 노아", () =>
        {
            At(2109); m.RollBall();
            At(2114); Assert(m.CanSpill, "cup"); m.SpillCup();
            At(2128); m.SkipSong();
            At(2138); m.BuzzPhone();
            At(2155);
            Assert(s().Ending == EndingId.E4, "E4");
        }, false);
        Test("06 계단에서 막힘 (E2, 휴대폰 없이)", () =>
        {
            At(2106); m.RollBall(); At(2139); m.SkipSong(); At(2251); m.SkipSong(); At(2309); m.RollBall();
            At(2359); Assert(!s().Ended && Find("M20") > 0 && Find("M21") > 0 && s().Received(Max) && m.CanBlockStairs, "blocked once, tee received");
        }, false);
        Test("07 헤드폰을 쓴 노아 (E4, 컵 없이)", () =>
        {
            At(2109); m.RollBall(); At(2128); m.SkipSong(); At(2138); m.BuzzPhone();
            At(2200); Assert(!s().Ended && Find("N25") > 0 && Find("N40") < 0, "not heard");
            Assert((s().Forks & ForkId.F14) != 0, "F14");
        }, false);
        Test("08 제이미가 후드집업을 먼저", () =>
        {
            At(2140); m.StrengthenPunch();
            At(2207); m.SkipSong();
            At(2216); Assert(s().Hoodie == HoodieState.Jamie && s().Stained, "jamie hoodie");
            // 취기 3으로 23시 칵테일을 맞으면 잠든다. E1은 닫히고 스피커가 꺼진다.
            At(2308); Assert(s().Asleep && s().Active(Signal.SpeakerOff) && Find("J50") < 0, "asleep at 23:05");
        }, false);
        Test("09 위층 음악이 딜런을 부름 → 재시도", () =>
        {
            At(2140); m.StrengthenPunch();
            At(2215); m.SetRecordPlaying(true);
            At(2226); m.SkipSong(); At(2236); m.SkipSong();
            At(2244); Assert(m[Dylan].ActionId == "D50", "D50");
            At(2247); Assert(Find("S61") == 2245 && (s().Forks & ForkId.F12) != 0, "jess blocked upstairs");
            At(2250); m.SetRecordPlaying(false);
            At(2255); m.BuzzPhone();
            At(2257); m.SetRecordPlaying(true);
            At(2301); m.ShakeCloset();
            At(2310); Assert(s().Ending == EndingId.E3, "E3 retry");
        }, false);
        Test("10 23시 전 네온과 깨끗한 사진", () =>
        {
            At(2230); m.SetNeon(true);
            At(2232); Assert(!s().Active(Signal.NeonOn) && Find("S20") == 2230, "S20");
            At(2300); m.SetNeon(true);
            At(2310); Assert(Find("S32") > 0 && Find("J40") > 0 && !m.CanNeon, "photo + cooldown");
        }, false);
        Test("11 자정에 걸림", () =>
        {
            At(2113); m.SkipSong();
            At(2126); m.StrengthenPunch();
            At(2340); m.BuzzPhone();
            At(2356); m.SetNeon(true);
            At(2359); Assert(m[Jamie].ActionId == "J54", "door still opening");
            m.AdvanceMinutes(1); Assert(m.Loop > 1 || s().Now == 21 * 60, "regress");
        }, false);
        Test("13 TV 잡음과 컵 치우기", () =>
        {
            At(2105); Assert(m.CanGlitch, "tv on"); m.GlitchTv();
            Assert(m[Noah].ActionId == "N26" && s().TvStatic, "noah goes to the tv");
            At(2107); Assert(!s().TvStatic && s().TvOn && Find("이거 왜 이래?") == 2105, "fixed");
            At(2112); m.SpillCup();
            Assert(s().CupSpilt && s().Headphones == HeadphoneState.Carried && m[Noah].ActionId == "N22", "noah leaves to dry");
            At(2115); Assert(s().Headphones == HeadphoneState.Drying && s().CanHear, "drying at the bar");
            At(2122); Assert(!s().CupSpilt && (Find("J73") > 0 || Find("M45") > 0), "someone cleaned the cup");
        }, false);
        Test("14 제이미가 잠들면 TV를 끈다", () =>
        {
            At(2140); m.StrengthenPunch();
            At(2226); m.SkipSong(); At(2236); m.SkipSong();
            At(2250); Assert(s().Asleep && !s().TvOn && !m.CanGlitch, "tv off");
        }, false);
        // 무작위 입력으로도 예외 없이 돌고, 기본 불변식을 지키는지 본다.
        Test("12 무작위 입력 200회차", () =>
        {
            var endings = new int[5];
            for (int seed = 0; seed < 200; seed++)
            {
                m.Restart();
                var r = new Random(seed);
                for (int t = 0; t < 180 && !m.State.Ended; t++)
                {
                    var st = m.State;
                    if (r.Next(3) == 0) switch (r.Next(10))
                    {
                        case 0: m.SkipSong(); break;
                        case 1: m.SpillCup(); break;
                        case 2: m.SetNeon(true); break;
                        case 3: m.StrengthenPunch(); break;
                        case 4: m.SwapBoard(r.Next(6), r.Next(6)); break;
                        case 5: m.RollBall(); break;
                        case 6: m.BuzzPhone(); break;
                        case 7: m.SetRecordPlaying(!st.Active(Signal.RecordPlaying)); break;
                        case 8: m.ShakeCloset(); break;
                        case 9: m.GlitchTv(); break;
                    }
                    for (int k = 0; k < 2; k++) m.Advance(30);
                    if (m.Loop > 0 && m.State.Now == 21 * 60 && t > 0) break; // midnight regress
                    st = m.State;
                    Assert(st.Heat is >= 0 and <= 8 && st.Cold is >= 0 and <= 3 && st.Drunkenness <= 5 && st.FastSongsLeft >= 0, $"seed {seed} gauges");
                    Assert(!(st.Round && st.Ball != BallState.Table), $"seed {seed} ball in round");
                    foreach (Guest g in Enum.GetValues(typeof(Guest)))
                        Assert(!string.IsNullOrEmpty(m[g].ActionId) && !float.IsNaN(m[g].Position.x), $"seed {seed} {g} idle state");
                    Assert(!(st.Asleep && m[Jamie].RootId == "J50"), $"seed {seed} asleep jamie climbing");
                }
                endings[(int)m.State.Ending]++;
            }
            Console.WriteLine($"    무작위 200회차 결과: 미발견 {endings[0]}, E1 {endings[1]}, E2 {endings[2]}, E3 {endings[3]}, E4 {endings[4]}");
        }, false);
    }

    // SEARCH=1: random nights, then shrink the inputs that reached each ending to the fewest that still do.
    static void Do(PartySimulationManager m, int a, int x, int y)
    {
        switch (a)
        {
            case 0: m.SkipSong(); break; case 1: m.SpillCup(); break; case 2: m.SetNeon(true); break;
            case 3: m.StrengthenPunch(); break; case 4: m.SwapBoard(x, y); break; case 5: m.RollBall(); break;
            case 6: m.BuzzPhone(); break; case 7: m.SetRecordPlaying(!m.State.Active(Signal.RecordPlaying)); break;
            case 8: m.ShakeCloset(); break; case 9: m.GlitchTv(); break;
        }
    }
    static (EndingId, int) Play(PartySimulationManager m, System.Collections.Generic.List<(int t, int a, int x, int y)> plan)
    {
        m.Restart();
        for (int t = 0; t < 180 && !m.State.Ended; t++)
        {
            foreach (var p in plan) if (p.t == t) Do(m, p.a, p.x, p.y);
            for (int k = 0; k < 2; k++) m.Advance(30);
            if (m.State.Now == 21 * 60 && t > 0) break;
        }
        return (m.State.Ending, m.State.Now);
    }
    public static System.IO.TextWriter SearchOut;
    public static void Search(PartySimulationManager m)
    {
        string[] names = { "곡 넘기기", "컵", "네온", "술병", "칠판", "공", "휴대폰", "레코드", "옷장 흔들기", "TV" };
        var best = new System.Collections.Generic.Dictionary<EndingId, System.Collections.Generic.List<(int t, int a, int x, int y)>>();
        int runs = int.Parse(Environment.GetEnvironmentVariable("SEARCH") ?? "2000");
        for (int seed = 0; seed < runs; seed++)
        {
            var r = new Random(seed);
            var plan = new System.Collections.Generic.List<(int t, int a, int x, int y)>();
            int density = 2 + r.Next(5);
            for (int t = 0; t < 180; t++) if (r.Next(density) == 0) plan.Add((t, r.Next(10), r.Next(6), r.Next(6)));
            var (end, _) = Play(m, plan);
            if (end == EndingId.None) continue;
            // shrink
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int i = plan.Count - 1; i >= 0; i--)
                {
                    var trial = new System.Collections.Generic.List<(int t, int a, int x, int y)>(plan);
                    trial.RemoveAt(i);
                    if (Play(m, trial).Item1 == end) { plan = trial; changed = true; }
                }
            }
            bool byTime = Environment.GetEnvironmentVariable("SEARCHBY") == "time";
            if (!best.TryGetValue(end, out var old) || (byTime ? Play(m, plan).Item2 < Play(m, old).Item2 : plan.Count < old.Count)) best[end] = plan;
        }
        foreach (var kv in best)
        {
            var (end, at) = Play(m, kv.Value);
            SearchOut.WriteLine($"{kv.Key} @{at / 60:00}:{at % 60:00}  입력 {kv.Value.Count}개: " + string.Join(", ", kv.Value.ConvertAll(p => $"{21 + p.t / 60:00}:{p.t % 60:00} {names[p.a]}" + (p.a == 4 ? $"({p.x},{p.y})" : ""))));
        }
    }
}

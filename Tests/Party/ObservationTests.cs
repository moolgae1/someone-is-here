// Run in Play Mode with unity command script eval --file Tests/Party/ObservationTests.cs
// 연계판 시나리오. 같은 내용을 Tests/Party/Headless 에서 Unity 없이 돌릴 수 있다 (README 참고).
using System;
using System.Text;
using System.Linq;
using UnityEngine;
using HouseParty;
using static HouseParty.Guest;
var m=UnityEngine.Object.FindAnyObjectByType<PartySimulationManager>();
if (!Application.isPlaying || m.State==null) return "NO PLAY MODE";
var output=new StringBuilder();
m.SkipCinematics();
m.Paused=true;
int passed=0, failed=0;
void Assert(bool ok,string check){
    if (!ok) throw new Exception(m.State.Clock+" "+check+" ["+string.Join(",",Enum.GetValues(typeof(Guest)).Cast<Guest>().Select(g=>m[g].ActionId))+"]");
}
void At(int hhmm){
    int target=hhmm/100*60+hhmm%100;
    Assert(m.State.Now<=target,"backward");
    m.AdvanceMinutes(target-m.State.Now);
}
int Find(string text){
    var line=m.Journal.FirstOrDefault(l=>l.Contains(text));
    return line==null?-1:int.Parse(line.Substring(0,2))*100+int.Parse(line.Substring(3,2));
}
void Test(string name,Action body){
    try{m.Restart();body();passed++;output.AppendLine("PASS "+name+" @"+m.State.Clock+" "+m.State.Ending);}
    catch(Exception e){failed++;output.AppendLine("FAIL "+name+" "+e.Message+"\n"+string.Join("\n",m.Journal.TakeLast(8)));}
}
var s = (Func<PartyState>)(() => m.State);
Test("01 무개입", () => { At(2359); Assert(!m.State.Ended, "no ending"); });
Test("02 E1 제이미", () =>
{
    At(2140); m.StrengthenPunch();
    At(2205); Assert(s().Drunkenness == 2, "strong punch");
    At(2300); Assert(s().Hoodie == HoodieState.Noah, "noah wears hoodie");
    At(2307); Assert(s().Stained && m[Dylan].ActionId == "D21", "stain + water");
    At(2311); m.BuzzPhone();
    At(2312); m.SetNeon(true);
    At(2359);
    Assert(s().Ending == EndingId.E1, "E1");
});
Test("03 E2 맥스", () =>
{
    At(2119); m.RollBall();
    At(2122); m.RollBall();
    At(2137); Assert(!s().WindowOpen && s().NoahClosedWindow, "noah closed");
    At(2143); m.RollBall();
    At(2146); m.RollBall(); m.BuzzPhone();
    At(2200);
    Assert(s().Ending == EndingId.E2, "E2");
});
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
});
Test("05 E4 노아", () =>
{
    At(2112); Assert(m.CanSpill, "cup"); m.SpillCup();
    At(2119); m.RollBall();
    At(2122); m.RollBall();
    At(2125); m.RollBall();
    At(2143); m.BuzzPhone();
    At(2200);
    Assert(s().Ending == EndingId.E4, "E4");
});
Test("06 계단에서 막힘 (E2, 휴대폰 없이)", () =>
{
    At(2119); m.RollBall(); At(2122); m.RollBall(); At(2143); m.RollBall(); At(2146); m.RollBall();
    At(2150); Assert(m[Max].ActionId == "M21" && m[Dylan].ActionId == "D70", "errand");
    At(2153); Assert(s().Received(Max) && s().Heat == 0 && m.CanBlockStairs, "tee");
    At(2359); Assert(!s().Ended && Find("M20") == 2148, "one attempt");
});
Test("07 헤드폰을 쓴 노아 (E4, 컵 없이)", () =>
{
    At(2119); m.RollBall(); At(2122); m.RollBall(); At(2125); m.RollBall(); At(2143); m.BuzzPhone();
    At(2200); Assert(!s().Ended && Find("N25") > 0 && Find("N40") < 0, "not heard");
    Assert((s().Forks & ForkId.F14) != 0, "F14");
});
Test("08 제이미가 후드집업을 먼저", () =>
{
    At(2140); m.StrengthenPunch();
    At(2207); m.SkipSong();
    At(2216); Assert(s().Hoodie == HoodieState.Jamie && s().Stained, "jamie hoodie");
    // 취기 3으로 23시 칵테일을 맞으면 잠든다. E1은 닫히고 스피커가 꺼진다.
    At(2308); Assert(s().Asleep && s().Active(Signal.SpeakerOff) && Find("J50") < 0, "asleep at 23:05");
});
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
});
Test("10 23시 전 네온과 깨끗한 사진", () =>
{
    At(2230); m.SetNeon(true);
    At(2232); Assert(!s().Active(Signal.NeonOn) && Find("S20") == 2230, "S20");
    At(2300); m.SetNeon(true);
    At(2310); Assert(Find("S32") > 0 && Find("J40") > 0 && !m.CanNeon, "photo + cooldown");
});
Test("11 자정에 걸림", () =>
{
    At(2140); m.StrengthenPunch();
    At(2340); m.BuzzPhone();
    At(2356); m.SetNeon(true);
    At(2359); Assert(m[Jamie].ActionId == "J54", "door still opening");
    m.AdvanceMinutes(1); Assert(m.Loop > 1 || s().Now == 21 * 60, "regress");
});

m.Restart();
output.AppendLine(passed+" passed, "+failed+" failed");
return output.ToString();

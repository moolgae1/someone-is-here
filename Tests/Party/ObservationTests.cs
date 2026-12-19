// Run in Play Mode with unity command script eval --file Tests/Party/ObservationTests.cs
using System;
using System.Text;
using System.Linq;
using UnityEngine;
using HouseParty;
using HouseParty.UI;
using static HouseParty.Guest;
var m=UnityEngine.Object.FindAnyObjectByType<PartySimulationManager>();
if (!Application.isPlaying || m.State==null) return "NO PLAY MODE";
var bubble=UnityEngine.Object.FindAnyObjectByType<SpeechBubbleController>();
var output=new StringBuilder();
m.Paused=true;
int passed=0;
var j=m[Jamie]; var d=m[Dylan]; var s=m[Jess]; var n=m[Noah]; var x=m[Max];
void Assert(bool ok,string check){
    if (!ok) throw new Exception(m.State.Clock+" "+check+" ["+string.Join(",",new[]{j,d,s,n,x}.Select(a=>a.ActionId))+"]");
}
void At(int hhmm){
    int target=hhmm/100*60+hhmm%100;
    Assert(m.State.Now<=target,"backward");
    m.AdvanceMinutes(target-m.State.Now);
    Assert(m.State.Now==target,"expected "+hhmm);
}
void Test(string name,Action body){
    try{m.Restart();body();passed++;output.AppendLine("PASS "+name+" @"+m.State.Clock);}
    catch(Exception e){output.AppendLine("FAIL "+name+" "+e.Message+"\n"+string.Join("\n",m.Journal.TakeLast(8)));}
}
void Stain(){
    At(2140);m.StrengthenPunch();
    At(2205);Assert(m.State.Drunkenness==2&&!m.State.Stained,"first punch");
    At(2305);Assert(m.State.Drunkenness==3&&j.ActionId=="J30"&&!m.State.Stained,"second punch");
    At(2306);Assert(m.State.Stained&&j.ActionId=="J71","stain");
}
void Lost(){
    At(2104);m.ToggleBackDoor();At(2106);m.RollBall();
    Assert(x.ActionId=="M11"&&m.State.Ball==BallState.Lost,"lost");
    At(2108);Assert(x.ActionId=="M20","approach");
    At(2110);Assert(x.ActionId=="M21"&&!m.State.Round&&m.State.NextPlayer==0,"wait");
}
void Listen(){
    At(2125);m.SetRecordPlaying(true);
    At(2130);Assert(d.ActionId=="D20","D20");
    At(2132);m.SetSpeakerOff(true);Assert(s.ActionId=="S60"&&!m.ClosetGuarded,"search");
    At(2133);Assert(s.ActionId=="S62"&&s.Floor==2&&!m.State.Listening,"stairs");
    At(2135);Assert(m.State.Listening&&!s.Moving&&m.State.ListenUntil==21*60+38,"listen");
}
void E1(){
    Stain();At(2319);m.SetColdWind(true);Assert(m.State.Hoodie==HoodieOwner.Noah,"hoodie");
    At(2321);m.BuzzPhone();Assert(d.ActionId=="D30","phone");
    At(2322);Assert(d.ActionId=="D31"&&d.Until==23*60+37,"outside");
    At(2323);m.SetNeon(true);Assert(j.ActionId=="J50","J50");
    At(2324);Assert(j.ActionId=="J53"&&j.Floor==2,"stairs");
    At(2326);Assert(j.ActionId=="J54"&&!j.Moving&&!m.State.Ended,"open");
    At(2327);Assert(m.State.Ending==EndingId.E1,"E1");
}
Test("E1 Jamie 23:27",E1);
var replay=m.Journal.ToArray();
Test("E2 Max 21:25",()=>{
    Lost();At(2120);m.BuzzPhone();Assert(d.ActionId=="D30","phone");
    At(2121);Assert(x.ActionId=="M20"&&d.ActionId=="D31","depart");
    At(2122);Assert(x.ActionId=="M22"&&x.Floor==2,"cross");
    At(2124);Assert(x.ActionId=="M23"&&!m.State.Ended,"door");
    At(2125);Assert(m.State.Ending==EndingId.E2,"E2");
});
Test("E3 Jess 21:37",()=>{
    Listen();At(2136);m.ShakeCloset();Assert(s.ActionId=="S63"&&!m.State.Ended,"sound");
    At(2137);Assert(m.State.Ending==EndingId.E3,"E3");
});
Test("E4 Noah 21:35",()=>{
    At(2121);m.SetColdWind(true);At(2130);Assert(d.ActionId=="D20","D20");
    At(2131);Assert(n.ActionId=="N40","N40");
    At(2132);Assert(n.ActionId=="N42"&&n.Floor==2,"cross");
    At(2134);Assert(n.ActionId=="N43"&&!m.State.Ended,"open");
    At(2135);Assert(m.State.Ending==EndingId.E4,"E4");
});
Test("01 no input, 3 practices, midnight",()=>{
    int loop=m.Loop;
    for(int i=1;i<180;i++){
        m.AdvanceMinutes(1);
        Assert(new[]{j,d,s,n,x}.All(a=>a.Floor==1)&&!m.State.Ended,"no upstairs");
        Assert(new[]{j,d,s,n,x}.Count(a=>a.Moving&&PartyActions.Get(a.ActionId).Idle)<=1,"idle overlap");
        if(i%60==50) Assert(m.State.Practice&&s.ActionId=="S40"&&x.ActionId=="M02","practice");
    }
    m.AdvanceMinutes(1);Assert(m.Loop==loop+1&&m.State.Now==1260&&!m.State.Ended&&m.State.Drunkenness==0&&m.Discoveries.Count==4,"reset");
});
Test("02 bounce +2",()=>{
    At(2106);m.RollBall();Assert(x.ActionId=="M11","M11");
    At(2108);Assert(m.State.Ball==BallState.Table&&m.State.RoundAt==1272&&x.Floor==1,"recovered");
    At(2110);Assert(!m.State.Round,"delay");At(2112);Assert(j.ActionId=="J20"&&n.ActionId=="N20","same pair");
});
Test("03 timeout 38/39/41, retry 49",()=>{
    Listen();At(2138);m.ShakeCloset();Assert(s.ActionId=="S61"&&!m.State.Listening,"timeout");
    At(2139);Assert(s.ActionId=="S10"&&m.State.JessRetryAt==1309,"return");
    At(2141);Assert(!m.State.Active(Signal.SpeakerOff)&&s.Floor==1,"speaker");
    At(2149);m.SetSpeakerOff(true);Assert(s.ActionId=="S60","fresh music");
});
Test("04 D50/D51 21:20-35",()=>{
    At(2120);m.SetRecordPlaying(true);m.SetSpeakerOff(true);
    Assert(m.ClosetGuarded&&s.ActionId=="S60"&&d.Until==1295,"watch");
    At(2121);Assert(s.ActionId=="S62","stairs clear");
    At(2123);m.ShakeCloset();Assert(s.ActionId=="S61"&&m.Journal.Any(l=>l.Contains("D51")),"block");
    At(2135);Assert(d.ActionId=="D01"&&d.Floor==1,"return");
});
Test("05 photo block 23:32, retry E1 23:52",()=>{
    Stain();At(2325);m.SetColdWind(true);At(2330);Assert(d.ActionId=="D20","D20");
    At(2331);m.SetNeon(true);Assert(!m.State.Round&&d.ActionId=="D40"&&s.ActionId=="S31","photo");
    At(2332);m.SetColdWind(false);Assert(j.ActionId=="J51","D10");
    At(2333);Assert(j.ActionId=="J52","wipe");
    At(2335);Assert(s.ActionId=="S32"&&!m.State.Wet&&m.State.Stained,"stain remains");
    At(2337);Assert(m.State.PhotoAt==1427&&!m.CanNeon,"cooldown");
    At(2344);m.SetColdWind(true);At(2346);m.BuzzPhone();m.SetNeon(true);Assert(!m.State.Active(Signal.NeonOn),"too early");
    At(2347);Assert(m.CanNeon,"can retry");At(2348);m.SetNeon(true);At(2352);
    Assert(m.State.Ending==EndingId.E1&&m.State.Drunkenness==3,"retry");
});
Test("06 2->4, J70 then E2",()=>{
    At(2105);m.SkipSong();At(2108);m.SkipSong();At(2109);Assert(m.State.Drunkenness==2,"two toasts");
    m.StrengthenPunch();At(2205);Assert(m.State.Asleep&&!m.State.Ended&&j.ActionId=="J70"&&!m.Journal.Any(l=>l.Contains("J71")),"no warning");
    At(2300);m.SetNeon(true);At(2301);Assert(s.ActionId=="S32","no waiting");
    At(2304);m.ToggleBackDoor();m.RollBall();At(2309);m.BuzzPhone();At(2314);Assert(m.State.Ending==EndingId.E2,"E2 still open");
});
Test("07 delayed J41 2+4+2 and J42",()=>{
    At(2140);m.StrengthenPunch();At(2305);m.SetNeon(true);
    At(2307);Assert(j.ActionId=="J41"&&m.State.Hoodie==HoodieOwner.Jamie,"take");
    At(2310);Assert(s.ActionId=="S31"&&!m.State.Round,"wait and skip round");
    At(2311);Assert(s.ActionId=="S32","shoot");
    At(2313);Assert(j.ActionId=="J42","return");At(2314);Assert(m.State.Hoodie==HoodieOwner.Sofa&&m.State.Stained,"returned");
});
Test("08 buzz expires 21:33, reuse 21:38",()=>{
    At(2131);m.BuzzPhone();m.BuzzPhone();At(2133);Assert(!m.State.Active(Signal.PhoneBuzz)&&m.State.PhonePresent,"expired");
    At(2138);Assert(d.ActionId=="D01"&&m.Journal.Count(l=>l.Contains("폰 아냐"))==1,"once");
    m.BuzzPhone();Assert(d.ActionId=="D30"&&m.State.PhoneUsed&&!m.CanBuzz,"retry");
});
Test("09 N20, D70, blanket, 5/30 min",()=>{
    m.SetColdWind(true);At(2110);Assert(n.ActionId=="N20","pong first");At(2118);Assert(n.ActionId=="N40","depart");
    At(2119);Assert(d.ActionId=="D70"&&n.ActionId=="N41"&&!m.CanBlockStairs,"delivery");
    At(2122);Assert(m.State.HasBlanket&&m.State.BlanketRetryAt==1312,"blanket");
    At(2133);Assert(m.State.HasBlanket&&n.ActionId!="N40","same wind");
    m.SetColdWind(false);At(2137);Assert(m.State.HasBlanket,"4 min");
    At(2138);Assert(!m.State.HasBlanket&&n.ActionId=="N12","5 min");At(2139);m.SetColdWind(true);
    At(2151);Assert(n.ActionId!="N40","cooldown");At(2152);Assert(n.ActionId=="N40","retry");
});
Test("10 return ball, max(original, now+3)",()=>{
    Lost();At(2120);m.ReturnBall();Assert(m.State.RoundAt==1283&&x.ActionId=="M30","late");
    m.BuzzPhone();At(2123);Assert(m.State.Round&&x.Floor==1&&j.ActionId=="J20","resumed");
    m.Restart();At(2118);m.ToggleBackDoor();m.RollBall();At(2122);m.ReturnBall();Assert(m.State.RoundAt==1290,"early");
    At(2130);Assert(d.ActionId=="D20","order restored");
});
Test("11 23:59 success vs midnight",()=>{
    foreach(int minute in new[]{2355,2356}){
        m.Restart();Stain();At(2352);m.SetColdWind(true);m.BuzzPhone();At(minute);m.SetNeon(true);
        m.AdvanceMinutes(3);Assert(j.ActionId=="J54"&&!m.State.Ended,"opening");
        m.AdvanceMinutes(1);
        Assert(minute==2355?m.State.Ending==EndingId.E1&&m.State.Clock=="23:59":m.State.Now==1260&&!m.State.Ended,"midnight");
    }
});
Test("12 Dylan + Me, O10 ignored",()=>{
    m.SwapBoard(2,4);At(2130);Assert(m.State.Practice&&d.ActionId=="D20"&&!m.State.InMatch(PongPlayer.Max),"solo");
    m.ShakeCloset();m.RollBall();At(2131);Assert(x.ActionId=="M03"&&m.State.Ball==BallState.Table&&x.Floor==1,"referee");
});
Test("deterministic full E1 journal",()=>{E1();Assert(replay.SequenceEqual(m.Journal),"replay");});
Test("Dialogue → single bubble",()=>{
    At(2105);m.SetColdWind(true);Assert(bubble.GetBubbleView(Noah).IsActive,"Noah");
    At(2106);m.SwapBoard(0,1);
    Assert(bubble.GetBubbleView(Max).IsActive&&!bubble.GetBubbleView(Noah).IsActive&&bubble.GetBubbleView(Max).CurrentSpeaker=="맥스","Max only");
});
Test("M21 uses D70 opening",()=>{
    m.SetColdWind(true); Lost(); At(2111);
    Assert(d.ActionId=="D70"&&x.ActionId=="M20","delivery window");
    At(2112); Assert(x.ActionId=="M22","Max upstairs");
    At(2115); Assert(m.State.Ending==EndingId.E2&&m.State.HasBlanket,"passed before return");
});
Test("D51 gives blanket in 1 min",()=>{
    At(2120);m.SetColdWind(true); At(2122);m.SetRecordPlaying(true);m.SetSpeakerOff(true);
    At(2133);Assert(n.ActionId=="N41"&&n.Until==1294&&m.ClosetGuarded,"upstairs blanket");
    At(2134);Assert(m.State.HasBlanket&&d.ActionId=="D50","guard preserved");
});
Test("M20 and J50 tie -> E1",()=>{
    Stain(); At(2320);m.ToggleBackDoor();m.RollBall();
    At(2323);m.SetColdWind(true);At(2325);m.BuzzPhone();
    At(2326);m.SetNeon(true);Assert(j.ActionId=="J50"&&x.ActionId=="M20","depart together");
    At(2329);Assert(j.ActionId=="J54"&&x.ActionId=="M23","two doors");
    At(2330);Assert(m.State.Ending==EndingId.E1,"tie");
});
Test("S31 8 min cap, finish clothing after S32",()=>{
    At(2140);m.StrengthenPunch();At(2300);m.SetNeon(true);
    At(2307);Assert(j.ActionId=="J41"&&s.ActionId=="S31","late hoodie");
    At(2308);Assert(s.ActionId=="S32","cap");
    At(2310);Assert(j.ActionId=="J41"&&!m.State.Active(Signal.Photo),"finish separately");
    At(2311);Assert(j.ActionId=="J42","return");At(2312);Assert(m.State.Hoodie==HoodieOwner.Sofa,"sofa");
});
Test("O02/O04 limits and 1->3 without stain",()=>{
    At(2105);m.StrengthenPunch();m.SkipSong();m.SkipSong();
    Assert(m.State.FastSongsLeft==1&&j.ActionId=="J14","once");
    At(2106);Assert(m.State.StrongPunch&&m.State.Drunkenness==1,"J14 normal");
    m.SetSpeakerOff(true);Assert(!m.State.Active(Signal.FastSong)&&!m.CanSkip,"interrupted");
    At(2205);Assert(m.State.Drunkenness==3&&!m.State.Stained&&j.ActionId=="J71","1 to 3");
    At(2206);m.SkipSong();At(2207);Assert(m.State.Asleep&&!m.CanSkip&&!m.CanStrengthen,"3 to 4");
});
Test("O08 expiry boundary, O14 stays open",()=>{
    At(2103);m.BuzzPhone();At(2105);Assert(m.CanBuzz&&d.ActionId=="D01","expired at 05");
    m.ToggleBackDoor();m.BuzzPhone();At(2121);Assert(m.State.BackDoorOpen&&m.CanBlockStairs&&!m.CanBuzz,"retained");
});
Test("O10 early, repeated and last minute",()=>{
    At(2125);m.SetRecordPlaying(true);At(2132);m.SetSpeakerOff(true);At(2134);m.ShakeCloset();
    Assert(!m.CanShake,"once");At(2135);Assert(m.CanShake&&m.State.Listening,"no buffered sound");
    At(2137);m.ShakeCloset();At(2138);Assert(m.State.Ending==EndingId.E3,"last valid sound");
});
Test("O05 before 23 stays early during S11",()=>{
    At(2259);m.SkipSong();m.SetNeon(true);At(2301);
    Assert(s.ActionId=="S20","early time retained");At(2302);Assert(m.CanNeon,"no cooldown");
});
Test("D31 return on stair arrival blocks",()=>{
    At(2105);m.BuzzPhone();At(2110);m.SetColdWind(true);At(2120);Assert(n.ActionId=="N40","approach");
    At(2121);Assert(d.ActionId=="D70"&&n.ActionId=="N41","return first");
});
Test("O06 in match changes only next call",()=>{
    At(2110);m.SwapBoard(1,3);Assert(n.ActionId=="N20"&&d.ActionId=="D01","players fixed");
    At(2130);Assert(n.ActionId=="N20"&&d.ActionId=="D01","next pair");
});
Test("S62 new D50 blocks opening; S63 already opening is safe",()=>{
    foreach(bool shakeFirst in new[]{false,true}){
        m.Restart();At(2125);m.SetRecordPlaying(true);At(2134);m.SetSpeakerOff(true);
        At(2137);m.SetRecordPlaying(false);At(2138);
        Assert(m.State.Listening&&d.ActionId=="D01","listen");
        if(shakeFirst)m.ShakeCloset();
        m.SetRecordPlaying(true);
        if(!shakeFirst)m.ShakeCloset();
        Assert(m.ClosetGuarded&&s.ActionId==(shakeFirst?"S63":"S61"),"check at opening");
        At(2139);Assert(m.State.Ended==shakeFirst,"opening result");
    }
});
Test("D20 ends before photo and phone can release D40",()=>{
    Stain();At(2326);m.SetColdWind(true);At(2331);m.SetNeon(true);m.BuzzPhone();
    Assert(d.ActionId=="D30"&&!m.State.Round,"immediate");
    At(2335);Assert(m.State.Ending==EndingId.E1,"J50 succeeds");
});
m.Restart();
return output.ToString()+"passed="+passed;
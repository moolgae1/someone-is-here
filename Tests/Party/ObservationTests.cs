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
void Listen(){
    At(2125);m.SetRecordPlaying(true);
    At(2130);Assert(d.ActionId=="D20","D20");
    At(2132);m.SetSpeakerOff(true);Assert(s.ActionId=="S60"&&!m.ClosetGuarded,"search");
    At(2133);Assert(s.ActionId=="S62"&&s.Floor==2&&!m.State.Listening,"stairs");
    At(2135);Assert(m.State.Listening&&!s.Moving&&m.State.ListenUntil==21*60+38,"listen");
}

void Drinks(){
    At(2120);m.SkipSong();At(2121);Assert(m.State.Drunkenness==1,"first toast");
    At(2205);Assert(m.State.Drunkenness==2,"regular cocktail");
    At(2236);m.SkipSong();At(2238);Assert(x.ActionId=="M10"&&j.ActionId=="J14","delayed toast");
    At(2239);Assert(m.State.Drunkenness==3,"second toast");
}
void Sleep(){
    Drinks();At(2305);Assert(j.ActionId=="J70"&&!m.State.OnSofa&&m.State.Drunkenness==4,"lie down");
    At(2307);Assert(m.State.OnSofa&&m.State.Hoodie==HoodieState.Held,"pick up hoodie");
    At(2308);Assert(m.State.Hoodie==HoodieState.Hanger&&!m.State.SpareHanger,"hanger occupied");
}
void Blanket(){
    At(2139);m.SetColdWind(true);At(2142);m.ToggleWindow();
    At(2149);Assert(!m.State.Active(Signal.ColdWind)&&m.State.WindowOpen&&n.ActionId=="N19","turn fan");
    At(2151);Assert(n.ActionId=="N40","depart");
    At(2152);Assert(d.ActionId=="D70"&&n.ActionId=="N41","stairs blocked");
    At(2155);Assert(m.State.Blanket==BlanketState.Worn&&m.State.WindowOpen,"receive");
    At(2156);Assert(!m.State.WindowOpen,"return closes window");
    At(2201);Assert(m.State.Blanket==BlanketState.Folded,"fold");
}
void E1(){
    Stain();At(2312);m.BuzzPhone();Assert(d.ActionId=="D30","phone");
    At(2319);m.SetColdWind(true);At(2321);
    Assert(d.ActionId=="D34"&&m.State.Hoodie==HoodieState.Noah,"smoke and hoodie");
    At(2323);m.SetNeon(true);Assert(d.ActionId=="D35"&&j.ActionId=="J50","outside");
    At(2324);Assert(j.ActionId=="J53"&&j.Floor==2,"stairs");
    At(2326);Assert(j.ActionId=="J54"&&!m.State.Ended,"open");
    At(2327);Assert(m.State.Ending==EndingId.E1,"E1");
}
Test("E1 Jamie 23:27",E1);
// The optional heating hint varies by loop. The story events must replay in order.
string[] StoryLog()=>m.Journal.Where(l=>!l.Contains("J65")&&!l.Contains(PartyActions.Get("J65").Line)).ToArray();
var replay=StoryLog();
Test("E2 Max 23:25, hoodie on sofa",()=>{
    Drinks();At(2306);m.BuzzPhone();At(2307);Assert(m.State.OnSofa&&m.State.Hoodie==HoodieState.Held,"N13");
    At(2308);Assert(m.State.Hoodie==HoodieState.Hanger&&!m.State.SpareHanger,"N14");
    At(2315);Assert(d.ActionId=="D34","smoke");
    At(2317);Assert(d.ActionId=="D35","outside");At(2320);m.RollBall();
    Assert(x.ActionId=="M11"&&m.State.RoundAt==1412,"first roll +2");
    At(2321);Assert(x.ActionId=="M20","hanger occupied");
    At(2322);Assert(x.ActionId=="M22"&&x.Floor==2,"stairs");
    At(2324);Assert(x.ActionId=="M23"&&!m.State.Ended,"opening");
    At(2325);Assert(m.State.Ending==EndingId.E2,"E2");
});
Test("E2 Max 23:27, Noah wearing hoodie",()=>{
    Drinks();At(2301);m.SetColdWind(true);At(2303);m.SetColdWind(false);
    At(2306);m.BuzzPhone();At(2307);Assert(m.State.Asleep&&m.State.Hoodie==HoodieState.Noah,"still wearing");
    At(2308);Assert(n.ActionId=="N12","take off after 5");
    At(2309);Assert(m.State.Hoodie==HoodieState.Hanger,"hang after 1");
    At(2322);m.RollBall();At(2324);Assert(x.ActionId=="M22"&&x.Floor==2,"stairs");
    At(2326);Assert(x.ActionId=="M23","opening");At(2327);Assert(m.State.Ending==EndingId.E2,"E2");
});
Test("E3 Jess 21:37",()=>{
    Listen();At(2136);m.ShakeCloset();Assert(s.ActionId=="S63"&&!m.State.Ended,"sound");
    At(2137);Assert(m.State.Ending==EndingId.E3,"E3");
});

Test("E4 Noah 21:37, Jamie awake",()=>{
    At(2121);m.SetColdWind(true);At(2124);m.ToggleWindow();
    At(2130);Assert(d.ActionId=="D20"&&m.State.Active(Signal.ColdWind),"D20");
    At(2131);Assert(n.ActionId=="N19"&&!m.State.Active(Signal.ColdWind)&&m.State.WindowOpen,"fan off");
    At(2133);Assert(n.ActionId=="N40","N40");At(2134);Assert(n.ActionId=="N42"&&n.Floor==2,"cross");
    At(2136);Assert(n.ActionId=="N43"&&!m.State.Ended,"open");At(2137);Assert(m.State.Ending==EndingId.E4,"E4");
});
Test("E4 Noah 23:35, Jamie asleep",()=>{
    Sleep();At(2319);m.SetColdWind(true);At(2322);m.ToggleWindow();
    Assert(m.State.Hoodie==HoodieState.Cover,"N44");
    At(2329);Assert(!m.State.Active(Signal.ColdWind)&&m.State.WindowOpen,"fan off");
    At(2331);Assert(n.ActionId=="N40"&&d.ActionId=="D20","depart");
    At(2332);Assert(n.ActionId=="N42","stairs");At(2334);Assert(n.ActionId=="N43","open");
    At(2335);Assert(m.State.Ending==EndingId.E4,"E4");
});
Test("01 no input, 3 practices, midnight",()=>{
    int loop=m.Loop;
    for(int i=1;i<180;i++){
        m.AdvanceMinutes(1);
        Assert(new[]{j,d,s,n,x}.All(a=>a.Floor==1)&&!m.State.Ended,"no upstairs");
        Assert(new[]{j,d,s,n,x}.All(a=>!string.IsNullOrEmpty(a.ActionId)),"missing action");
        Assert(new[]{j,d,s,n,x}.Count(a=>a.Moving&&PartyActions.Get(a.ActionId).Idle)<=1,"idle overlap");
        if(i%60==50) Assert(m.State.Practice&&s.ActionId=="S40"&&x.ActionId=="M02","practice");
    }
    m.AdvanceMinutes(1);Assert(m.Loop==loop+1&&m.State.Now==1260&&!m.State.Ended&&m.State.Drunkenness==0&&m.Discoveries.Count==4,"reset");
});

Test("02 two rolls postpone the same pair by four minutes",()=>{
    At(2121);var order=m.State.Board.ToArray();m.RollBall();
    Assert(x.ActionId=="M11"&&m.State.Ball==BallState.Falling&&!m.CanRoll,"roll");
    m.RollBall();At(2122);Assert(x.ActionId=="M14"&&m.State.RoundAt==1292,"one delay");
    At(2123);Assert(m.State.Ball==BallState.Table&&m.CanRoll,"recovered");
    At(2125);m.RollBall();At(2127);Assert(m.State.Ball==BallState.Table&&!m.State.SpareHanger&&m.State.RoundAt==1294,"second recovery");
    At(2130);Assert(!m.State.Round&&m.State.Board.SequenceEqual(order),"order unchanged");
    At(2134);Assert(m.State.Round&&d.ActionId=="D20"&&m.State.RoundAt==1314,"20 minute spacing");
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

Test("05 photo block 23:32 and E1 retry 23:52",()=>{
    Stain();At(2325);m.SetColdWind(true);At(2330);Assert(d.ActionId=="D20","D20");
    At(2331);m.SetNeon(true);Assert(!m.State.Round&&d.ActionId=="D40"&&s.ActionId=="S31","interrupted");
    At(2332);m.SetColdWind(false);Assert(j.ActionId=="J51","blocked");
    At(2333);Assert(j.ActionId=="J52","wipe");At(2335);Assert(s.ActionId=="S32"&&m.State.Stained&&!m.State.Wet,"shoot");
    At(2337);Assert(m.State.PhotoAt==1427&&!m.CanNeon,"cooldown");
    At(2339);m.BuzzPhone();At(2344);m.SetColdWind(true);At(2346);m.SetNeon(true);Assert(!m.State.Active(Signal.NeonOn),"too early");
    At(2347);Assert(m.CanNeon,"retry");At(2348);m.SetNeon(true);At(2352);Assert(m.State.Ending==EndingId.E1,"retry E1");
});
Test("06 strong punch skips warning, hoodie gets hung",()=>{
    At(2105);m.SkipSong();At(2108);m.SkipSong();At(2109);Assert(m.State.Drunkenness==2,"two toasts");
    m.StrengthenPunch();At(2205);Assert(m.State.Drunkenness==4&&j.ActionId=="J70"&&!m.Journal.Any(l=>l.Contains("J71")),"no warning");
    At(2207);Assert(m.State.OnSofa&&m.State.Hoodie==HoodieState.Held,"N13");
    At(2208);Assert(m.State.Hoodie==HoodieState.Hanger,"N14");
});
Test("07 delayed J41 2+4+2 and J42",()=>{
    At(2140);m.StrengthenPunch();At(2305);m.SetNeon(true);
    At(2307);Assert(j.ActionId=="J41"&&m.State.Hoodie==HoodieState.Jamie,"take");
    At(2310);Assert(s.ActionId=="S31"&&!m.State.Round,"wait and skip round");
    At(2311);Assert(s.ActionId=="S32","shoot");
    At(2313);Assert(j.ActionId=="J42","return");At(2314);Assert(m.State.Hoodie==HoodieState.Sofa&&m.State.Stained,"returned");
});
Test("J41 finishes during S32, keep hoodie until shutter closes",()=>{
    At(2140);m.StrengthenPunch();At(2302);m.SetNeon(true);
    At(2307);Assert(j.ActionId=="J41","hoodie started");
    At(2311);Assert(s.ActionId=="S32"&&j.ActionId=="J41"&&m.State.Hoodie==HoodieState.Jamie,"hold through S32");
    At(2312);Assert(j.ActionId=="J42","return after photo");At(2313);Assert(m.State.Hoodie==HoodieState.Sofa,"released");
});
Test("08 buzz expires 21:33, reuse 21:38",()=>{
    At(2131);m.BuzzPhone();m.BuzzPhone();At(2133);Assert(!m.State.Active(Signal.PhoneBuzz)&&m.State.PhonePresent,"expired");
    At(2138);Assert(d.ActionId=="D01"&&m.Journal.Count(l=>l.Contains("폰 아냐"))==1,"once");
    m.BuzzPhone();Assert(d.ActionId=="D30"&&m.State.PhoneUsed&&!m.CanBuzz,"retry");
});

Test("09 blocked at stairs, blanket delivered then folded",Blanket);
Test("10 D71 gives a spare and closes E2",()=>{
    Sleep();At(2320);m.RollBall();At(2321);Assert(x.ActionId=="M20","depart");
    At(2322);Assert(x.ActionId=="M21"&&d.ActionId=="D71","block");
    At(2325);Assert(m.State.SpareHanger&&x.ActionId=="M14","receive");
    At(2326);Assert(m.State.Ball==BallState.Table&&m.State.RoundAt==1412,"one delay");
    m.BuzzPhone();At(2341);m.RollBall();At(2342);Assert(x.ActionId=="M14"&&d.ActionId=="D35","use spare");
    At(2343);Assert(m.State.Ball==BallState.Table&&m.State.SpareHanger&&!m.State.Ended,"kept spare");
});
Test("11 23:59 success vs midnight",()=>{
    foreach(int minute in new[]{2355,2356}){
        m.Restart();Stain();At(2343);m.BuzzPhone();At(2352);m.SetColdWind(true);At(minute);m.SetNeon(true);
        m.AdvanceMinutes(3);Assert(j.ActionId=="J54"&&!m.State.Ended,"opening");m.AdvanceMinutes(1);
        Assert(minute==2355?m.State.Ending==EndingId.E1:m.State.Now==1260&&!m.State.Ended,"midnight precedence");
    }
});
Test("12 D51 and D72 keep D50 deadline",()=>{
    Sleep();At(2320);m.SetRecordPlaying(true);m.SetSpeakerOff(true);m.RollBall();
    At(2322);Assert(x.ActionId=="M22","stairs clear");
    At(2324);Assert(x.ActionId=="M21"&&m.Journal.Any(l=>l.Contains("D72"))&&d.ActionId=="D50"&&d.Until==1415,"bedroom blocked");
    At(2326);Assert(x.ActionId=="M14"&&x.Floor==1&&m.State.SpareHanger,"return");
    At(2327);Assert(m.State.Ball==BallState.Table&&m.State.SpareHanger&&d.Until==1415,"recover");
});

Test("Noah A window first, fan cannot interrupt",()=>{
    At(2105);m.ToggleWindow();Assert(n.ActionId=="N15","inspect window");
    At(2106);m.SetColdWind(true);Assert(n.ActionId=="N15"&&m.State.Hoodie==HoodieState.Sofa,"finish inspection first");
    At(2107);Assert(!m.State.WindowOpen&&m.State.Active(Signal.ColdWind),"closed after two");
    At(2108);Assert(m.State.Hoodie==HoodieState.Noah,"fan reaction resumes");
});
Test("Noah B four cold minutes survive the round",()=>{
    At(2106);m.SetColdWind(true);At(2110);Assert(n.ActionId=="N20"&&m.State.ColdMinutes==4,"four minutes");
    At(2112);m.ToggleWindow();At(2117);Assert(m.State.WindowOpen&&m.State.ColdMinutes==4,"frozen while playing");
    At(2119);Assert(!m.State.WindowOpen&&m.State.Hoodie==HoodieState.Noah&&m.State.Active(Signal.ColdWind),"return closes window");
    At(2123);Assert(m.State.Active(Signal.ColdWind),"not yet ten");At(2125);Assert(!m.State.Active(Signal.ColdWind)&&m.State.Blanket==BlanketState.Upstairs,"fan only");
});
Test("Noah C reuse blanket, hoodie first",()=>{
    Blanket();At(2202);Assert(m.State.Hoodie==HoodieState.Sofa,"hoodie on right");
    m.SwapBoard(1,3);m.SetColdWind(true);
    At(2203);Assert(m.State.Hoodie==HoodieState.Noah&&m.State.Blanket==BlanketState.Worn,"wear both");
    At(2212);Assert(!m.State.Active(Signal.ColdWind)&&!m.State.WindowOpen,"turn fan");
    At(2217);Assert(m.State.Blanket==BlanketState.Folded&&n.ActionId=="N12","fold and undress");
    At(2218);Assert(m.State.Hoodie==HoodieState.Sofa,"put down");
});
Test("Noah D reuse blanket with open window",()=>{
    Blanket();At(2202);m.SwapBoard(1,3);m.SetColdWind(true);At(2204);m.ToggleWindow();
    At(2212);Assert(!m.State.Active(Signal.ColdWind)&&m.State.WindowOpen&&m.State.Blanket==BlanketState.Worn,"window stays open");
    At(2219);Assert(n.Floor==1&&m.State.WindowOpen&&m.State.Blanket==BlanketState.Worn&&m.Journal.Count(l=>l.Contains("D70"))==1,"no second search");
    m.ToggleWindow();At(2224);Assert(m.State.Blanket==BlanketState.Folded,"fold after warmth");
});
Test("Noah E M11 checks occupancy once and M20 commits",()=>{
    foreach(bool coverFirst in new[]{true,false}){
        m.Restart();Sleep();At(2319);m.SetColdWind(true);At(2320);
        if(coverFirst)m.ToggleWindow();
        m.RollBall();At(2321);
        if(!coverFirst)m.ToggleWindow();
        Assert(m.State.Hoodie==HoodieState.Cover&&x.ActionId==(coverFirst?"M14":"M20"),"hanger check");
        At(2322);Assert(coverFirst?m.State.Ball==BallState.Table:x.ActionId=="M21"&&d.ActionId=="D71","committed decision");
    }
});
Test("Noah F bedroom block, receive upstairs and return",()=>{
    At(2121);m.SetColdWind(true);At(2124);m.ToggleWindow();
    At(2125);m.SetRecordPlaying(true);m.SetSpeakerOff(true);
    At(2134);Assert(n.ActionId=="N42"&&d.ActionId=="D50","stairs clear");
    At(2136);Assert(n.ActionId=="N41"&&n.Floor==2,"bedroom blocked");
    At(2137);Assert(n.ActionId=="N47"&&m.State.Blanket==BlanketState.Worn&&d.ActionId=="D50","received");
    At(2140);Assert(!m.State.WindowOpen&&n.Floor==1&&d.ActionId=="D01","return in three");
    At(2145);Assert(m.State.Blanket==BlanketState.Folded&&!m.Journal.Any(l=>l.Contains("D70")),"fold, no delivery trip");
});
Test("Player turning fan or closing window cancels search",()=>{
    foreach(bool stopFan in new[]{true,false}){
        m.Restart();At(2121);m.SetColdWind(true);At(2124);m.ToggleWindow();
        if(stopFan){At(2129);m.SetColdWind(false);m.SetColdWind(true);}
        else {At(2132);m.ToggleWindow();}
        At(2137);Assert(!m.State.Ended&&n.Floor==1&&!m.Journal.Any(l=>l.Contains("N40")),"no search");
    }
});
Test("O08 carry phone, guard bedroom, exit, return after 28",()=>{
    At(2103);m.BuzzPhone();At(2105);Assert(m.CanBuzz&&d.ActionId=="D01","expired before D02 ends");
    At(2120);m.BuzzPhone();Assert(d.ActionId=="D30"&&!m.CanBuzz&&m.State.Active(Signal.PhoneBuzz),"collect");
    At(2121);Assert(d.ActionId=="D31"&&!m.State.Active(Signal.PhoneBuzz),"stairs");
    At(2123);Assert(d.ActionId=="D32"&&m.ClosetGuarded&&!m.CanBlockStairs,"nightstand");
    At(2127);Assert(d.ActionId=="D33"&&m.ClosetGuarded,"return");
    At(2129);Assert(d.ActionId=="D34"&&!m.ClosetGuarded,"smoke line");
    At(2131);Assert(d.ActionId=="D35"&&!m.CanBlockStairs,"outside");
    At(2146);Assert(d.ActionId=="D36","enter");
    At(2148);Assert(d.ActionId=="D01"&&m.CanBlockStairs&&!m.CanBuzz,"guard");
});
Test("O07 rolls before Max walks and follows him back",()=>{
    At(2121);var origin=m.Map.PingPongBall.position;var start=x.Position;
    m.RollBall();m.Advance(1);Assert(x.Position==start&&m.State.Ball==BallState.Falling,"ball moves first");
    bool under=false,carried=false,placed=false;
    for(int i=1;i<120;i++){
        m.Advance(1);
        if(m.State.Ball==BallState.UnderFridge)under=true;
        if(m.State.Ball==BallState.Placing){Assert(carried,"pickup before placing");placed=true;}
        if(m.State.Ball==BallState.Carried){
            Assert(under&&Vector2.Distance(x.Position,m.Map.PingPongBall.position)<1.5f,"carry with Max");
            carried=true;
        }
    }
    Assert(placed&&m.State.Ball==BallState.Table&&Vector2.Distance(origin,m.Map.PingPongBall.position)<.001f,"placed on table");
});
Test("O06 keeps edits during M14",()=>{
    At(2121);m.RollBall();At(2122);m.SwapBoard(2,4);m.RollBall();
    At(2123);Assert(m.State.RoundAt==1292&&m.State.Ball==BallState.Table,"one delay");
    At(2132);Assert(m.State.Practice&&d.ActionId=="D20"&&m.State.Board[2]==PongPlayer.Me,"order kept");
});
Test("Hanging a hoodie and checking the hanger on the same minute",()=>{
    Drinks();At(2307);Assert(m.State.Hoodie==HoodieState.Held,"N13 before M11");
    m.RollBall();At(2308);
    Assert(m.State.Hoodie==HoodieState.Hanger&&x.ActionId=="M20","N14 before M11 decision");
});
Test("Noah waits until Max returns the borrowed hanger",()=>{
    Drinks();At(2306);m.RollBall();At(2307);
    Assert(m.State.HangerInUse&&m.State.Hoodie==HoodieState.Held&&x.ActionId=="M14","in use");
    At(2308);Assert(m.State.Hoodie==HoodieState.Hanger&&!m.State.HangerInUse&&m.State.Ball==BallState.Table,"handoff");
});
Test("Recovery later than the delayed round shifts the next call",()=>{
    Sleep();At(2329);m.RollBall();At(2332);
    Assert(!m.State.Round&&m.State.Ball==BallState.UnderFridge&&x.ActionId=="M21","wait for D71");
    At(2335);Assert(m.State.Ball==BallState.Table&&m.State.Round&&m.State.RoundAt==1435,"new clock from pickup");
});
Test("Midnight clears props and keeps discoveries",()=>{
    Sleep();At(2320);m.RollBall();At(2327);Assert(m.State.SpareHanger,"spare");
    At(2357);m.SetColdWind(true);m.ToggleWindow();m.AdvanceMinutes(3);
    Assert(m.State.Now==1260&&!m.State.SpareHanger&&!m.State.Active(Signal.ColdWind)&&!m.State.WindowOpen&&m.State.ColdMinutes==0,"fresh run");
    Assert(m.State.Ball==BallState.Table&&m.State.Blanket==BlanketState.Upstairs&&m.State.Hoodie==HoodieState.Sofa&&m.State.RoundAt==1270,"props reset");
});
Test("Dylan + Me, O10 ignored",()=>{
    m.SwapBoard(2,4);At(2130);Assert(m.State.Practice&&d.ActionId=="D20"&&!m.State.InMatch(PongPlayer.Max),"solo");
    m.ShakeCloset();m.RollBall();At(2131);Assert(x.ActionId=="M03"&&m.State.Ball==BallState.Table&&x.Floor==1,"referee");
});
Test("E1 story replay",()=>{E1();Assert(replay.SequenceEqual(StoryLog()),"replay");});
Test("Dialogue → single bubble",()=>{
    At(2105);m.SetColdWind(true);Assert(bubble.GetBubbleView(Noah).IsActive,"Noah");
    At(2106);m.SwapBoard(0,1);
    Assert(bubble.GetBubbleView(Max).IsActive&&!bubble.GetBubbleView(Noah).IsActive&&bubble.GetBubbleView(Max).CurrentSpeaker=="맥스","Max only");
});
Test("S31 8 min cap, finish clothing after S32",()=>{
    At(2140);m.StrengthenPunch();At(2300);m.SetNeon(true);
    At(2307);Assert(j.ActionId=="J41"&&s.ActionId=="S31","late hoodie");
    At(2308);Assert(s.ActionId=="S32","cap");
    At(2310);Assert(j.ActionId=="J41"&&!m.State.Active(Signal.Photo),"finish separately");
    At(2311);Assert(j.ActionId=="J42","return");At(2312);Assert(m.State.Hoodie==HoodieState.Sofa,"sofa");
});
Test("O02/O04 limits and 1->3 without stain",()=>{
    At(2105);m.StrengthenPunch();m.SkipSong();m.SkipSong();
    Assert(m.State.FastSongsLeft==1&&j.ActionId=="J14","once");
    At(2106);Assert(m.State.StrongPunch&&m.State.Drunkenness==1,"J14 normal");
    m.SetSpeakerOff(true);Assert(!m.State.Active(Signal.FastSong)&&!m.CanSkip,"interrupted");
    At(2205);Assert(m.State.Drunkenness==3&&!m.State.Stained&&j.ActionId=="J71","1 to 3");
    At(2206);m.SkipSong();At(2207);Assert(m.State.Asleep&&!m.CanSkip&&!m.CanStrengthen,"3 to 4");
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

m.Restart();
return output.ToString()+"passed="+passed;

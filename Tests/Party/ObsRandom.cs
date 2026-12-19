using UnityEngine;
using HouseParty;
using System.Linq;
using static HouseParty.Guest;
var m=Object.FindAnyObjectByType<PartySimulationManager>();
if (!Application.isPlaying) return "not playing";
m.Paused=true;
var a=new[]{m[Jamie],m[Dylan],m[Jess],m[Noah],m[Max]};
int ticks=0;
for(int seed=0;seed<32;seed++){
 m.Restart();
 var r=new System.Random(seed);
 for(int t=0;t<180 && !m.State.Ended;t++){
    var s=m.State;
    if(r.Next(4)==0) switch(r.Next(12)){
      case 0:m.SkipSong();break;
      case 1:m.SetSpeakerOff(true);break;
      case 2:m.SetNeon(true);break;
      case 3:m.StrengthenPunch();break;
      case 4:m.SwapBoard(r.Next(6),r.Next(6));break;
      case 5:m.ToggleBackDoor();break;
      case 6:m.RollBall();break;
      case 7:m.BuzzPhone();break;
      case 8:m.SetRecordPlaying(!s.Active(Signal.RecordPlaying));break;
      case 9:m.ShakeCloset();break;
      case 10:m.ReturnBall();break;
      case 11:m.SetColdWind(!s.Active(Signal.ColdWind));break;
    }
    for(int k=0;k<2;k++)m.Advance(30);
    if(a.Any(g=>string.IsNullOrEmpty(g.ActionId)||g.Floor!=(g.Position.x>12.5?2:1)||float.IsNaN(g.Position.x))||
       m.State.Round && m.State.Ball!=BallState.Table || m.State.FastSongsLeft<0 ||
       a.Count(g=>g.Moving&&PartyActions.Get(g.ActionId).Idle)>1)
       return $"FAIL seed {seed} minute {t} "+string.Join(", ",a.Select(g=>g.ActionId+g.Position));
    ticks++;
 }
}
m.Restart();
return $"PASS 32 seeded runs, {ticks} minutes";
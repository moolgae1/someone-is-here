using UnityEngine;
using UnityEditor;
using HouseParty;
using HouseParty.UI;
using static HouseParty.Guest;
var m=Object.FindAnyObjectByType<PartySimulationManager>();
var b=Object.FindAnyObjectByType<SpeechBubbleController>();
if (!Application.isPlaying) return "NOT PLAYING";
m.Paused=true;
m.Restart();
m.AdvanceMinutes(25);
m.SetRecordPlaying(true);
m.AdvanceMinutes(7);
m.SetSpeakerOff(true);
var j=m[Jess];
var old=j.Position;
int frame=Time.frameCount, last=frame, ground=0, upper=0, portals=0, visible=0;
int floor=j.Floor;
bool passage=false, stopped=false, wrong=false;
float maxStep=0;
var report="";
SessionState.SetString("ObsFrames","running");
void Sample(){
    if (!Application.isPlaying || !m) { EditorApplication.update-=Sample; return; }
    if (Time.frameCount==last) return;
    last=Time.frameCount;
    if(j.Floor!=floor){portals++;wrong|=j.Floor!=2||m.State.Clock!="21:33";floor=j.Floor;}
    else {
        float diff=Vector2.Distance(old,j.Position);
        if (diff>.0001f) {
            if(floor==1) ground++;else upper++;
            maxStep=Mathf.Max(maxStep,diff);
        }
    }
    old=j.Position;
    if (Vector2.Distance(old,m.Map.Passage)<.30f) passage=true;
    if(b.GetBubbleView(Jess).gameObject.activeInHierarchy && b.GetBubbleView(Jess).GetComponent<CanvasGroup>().alpha>.5f) visible++;
    if(m.State.Listening&&j.ActionId=="S62"&&!j.Moving&&m.State.Clock=="21:35"){
        stopped=Vector2.Distance(j.Position,m.Map.Bed_2F.position)<2.1f;
        m.ShakeCloset();
    }
    if (!m.State.Ended && m.State.Now<1298 && last-frame<5000) return;
    m.Paused=true;
    EditorApplication.update-=Sample;
    bool pass=ground>3&&upper>6&&portals==1&&!wrong&&visible>0&&passage&&stopped&&m.State.Ending==EndingId.E3&&m.State.Clock=="21:36";
    report=$"{(pass?"PASS":"FAIL")} actual frames {last-frame}, moving 1F={ground}, 2F={upper}, portals={portals}, passage={passage}, stopped at bed={stopped}, bubble visible frames={visible}, max sampled step={maxStep:F3}, end={m.State.Ending} {m.State.Clock}";
    SessionState.SetString("ObsFrames",report);
}
EditorApplication.update+=Sample;
m.Paused=false;
return "started "+frame+" "+j.ActionId+" "+j.Position+" -> "+j.Target;
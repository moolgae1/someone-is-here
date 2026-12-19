using System;
using System.Collections.Generic;
using static HouseParty.Place;
using static HouseParty.Kind;
using static HouseParty.Guest;
using static HouseParty.PartyState;

namespace HouseParty
{
    public enum Kind { Appointment, Reaction, Preference, Child }
    public enum Place
    {
        Here, Entrance, Kitchen, Pong, Spectator, Neon, HoodieThenNeon, Sofa, Stairs, Closet,
        Crowd, Chair, Guard, Phone, Outside, Patrol, DJ, Switch, Pizza, Ball, Board
    }

    public sealed class PartyAction
    {
        public readonly string Id, Title, Parent, Next, Line;
        public readonly Kind Kind;
        public readonly Place Place;
        public readonly int Priority, Minutes;
        public readonly Func<PartySimulationManager, bool> Condition;
        public readonly Signal? Pulse;
        public Guest Actor => Id[0] switch
        {
            'J' => Jamie, 'D' => Dylan, 'S' => Jess, 'N' => Noah, _ => Max
        };

        public PartyAction(string id, string title, Kind kind, int priority, Place place, int minutes,
            Func<PartySimulationManager, bool> when = null, string line = null, string parent = null,
            string next = null, Signal? pulse = null)
        {
            Id = id; Title = title; Kind = kind; Priority = priority; Place = place;
            Minutes = minutes; Condition = when; Line = line; Parent = parent; Next = next; Pulse = pulse;
        }
    }

    public static class PartyActions
    {
        public const int Travel = -1, Sequence = -2;
        // Children are entered only by Next or by an arrival/guard branch in the manager.
        // A pulse is tested before the predicate and consumed only by the winning action.
        public static readonly PartyAction[] Rows =
        {
            new("J01","손님맞이",Appointment,900,Entrance,5, m => !m.State.Greeted && m.State.Now >= Start,"어서 와, 다들!"),
            new("J10","칵테일 루틴",Appointment,900,Kitchen,Sequence,
                m => m.State.CocktailAt <= PhotoTime && m.State.Now >= m.State.CocktailAt, next:"J11"),
            new("J11","작업대로 이동",Child,0,Kitchen,Travel, parent:"J10",next:"J12"),
            new("J12","칵테일 만들기",Child,0,Kitchen,3, line:"정각마다 한 잔이 우리 집 룰이지",parent:"J10",next:"J13"),
            new("J13","마시기",Child,0,Kitchen,1, parent:"J10"),
            new("J14","건배 한 모금",Reaction,700,Here,1, m => m.SameRoom(Jamie,Max),"건배!",pulse:Signal.Toast),
            new("J20","비어퐁 참가",Appointment,900,Pong,8, m => m.State.Called == Jamie,"내 차례지?",pulse:Signal.PongCall),
            new("J30","흘리기",Reaction,850,Here,1, m => m.State.Spill,"아, 흰 티에 다 튀었잖아!"),
            new("J40","사진 참여",Reaction,750,Neon,3, m => !m.State.Wet,"오늘 흰 티 입길 잘했지?",pulse:Signal.Photo),
            new("J41","후드티로 가리기",Reaction,760,HoodieThenNeon,4, m => m.State.Wet && m.State.FreeHoodie,
                "이 후드티로 가리면 되겠다!",next:"J42",pulse:Signal.Photo),
            new("J42","후드티 반납",Child,0,Sofa,1, line:"덥다. 이제 벗어야지.",parent:"J41"),
            new("J50","갈아입으러 가기",Reaction,770,Stairs,Travel,
                m => m.State.Wet && !m.State.FreeHoodie && m.State.Now >= m.State.RetryAt,
                "잠깐만, 옷 좀 갈아입고 올게.",pulse:Signal.Photo),
            new("J51","차단당함",Child,0,Here,1, parent:"J50",next:"J52"),
            new("J52","행주로 닦기",Child,0,Kitchen,2, line:"그냥 대충 닦지 뭐.",parent:"J50"),
            new("J53","2층 옷장으로",Child,0,Closet,Travel, parent:"J50",next:"J54"),
            new("J54","옷장 열기",Child,0,Closet,1, line:"여기 사람 있어요!",parent:"J50"),
            new("J60","손님 챙기기",Preference,60,Crowd,3),
            new("J61","비어퐁 구경",Preference,40,Spectator,3, m => m.State.Round),
            new("J62","주방 정리",Preference,20,Kitchen,3),
            new("J63","앉아 쉬기",Preference,20,Chair,3, m => m.Map.FreeChair(m[Jamie]) != null),
            new("J64","휴대폰 소리 반응",Reaction,300,Here,0, m => m[Jamie].Floor == 1,"누구 폰이야?",pulse:Signal.PhoneBuzz),

            new("D01","계단 지키기",Preference,95,Guard,1),
            new("D10","계단 차단",Child,0,Here,1, line:"위층 화장실 물 넘쳤어, 올라가지 마.",parent:"D01"),
            new("D20","비어퐁 참가",Appointment,900,Pong,8, m => m.State.Called == Dylan,"어, 내 차례야?",pulse:Signal.PongCall),
            new("D30","휴대폰 회수",Reaction,950,Phone,Travel, m => m.State.PhonePresent,next:"D31",pulse:Signal.PhoneBuzz),
            new("D31","뒷문 밖에 숨기기",Child,0,Outside,15, parent:"D30",next:"D01"),
            new("D40","사진 거절",Reaction,700,Guard,0, line:"난 됐어.",next:"D01",pulse:Signal.Photo),
            new("D50","2층 확인",Reaction,850,Closet,15, m => m.State.Active(Signal.RecordPlaying) && m.State.Active(Signal.SpeakerOff)),
            new("D51","옷장 앞 차단",Child,0,Here,1, line:"여긴 아무것도 없어.",parent:"D50"),
            new("D60","불안하게 서성이기",Preference,10,Patrol,1, m => m.Map.NearStairs(m[Dylan])),
            new("D61","알리바이 흘리기",Reaction,300,Guard,0, m => m.State.NearStairs && m.State.Now >= m.State.AlibiAt,
                "걔? 아까 먼저 갔어."),

            new("S01","DJ 보기",Preference,70,DJ,3),
            new("S02","셀카 찍기",Preference,30,Neon,2),
            new("S03","무리에 끼기",Preference,40,Crowd,3),
            new("S10","음악 다시 켜기",Reaction,600,DJ,2, m => m.State.Active(Signal.SpeakerOff),"누가 음악 껐어?"),
            new("S11","춤추기",Reaction,400,Here,2, pulse:Signal.FastSong),
            new("S20","네온 끄기",Reaction,700,Switch,1, m => m.State.Active(Signal.NeonOn) && m.State.Now < PhotoTime,
                "아직 일러, 자정 직전에 찍자."),
            new("S30","단체사진",Reaction,900,Neon,Sequence,
                m => m.State.Active(Signal.NeonOn) && m.State.Now >= Math.Max(PhotoTime,m.State.PhotoAt),next:"S31"),
            new("S31","소집",Child,0,Neon,1, line:"다들 모여! 단체사진!",parent:"S30",next:"S32"),
            new("S32","촬영",Child,0,Neon,2, line:"하나, 둘, 셋!",parent:"S30"),
            new("S40","비어퐁 참가",Appointment,900,Pong,8, m => m.State.Called == Jess,pulse:Signal.PongCall),
            new("S50","네온 힌트",Appointment,900,Here,0, m => !m.State.HintGiven && m.State.Now >= PhotoTime + 50 * Minute,
                "누가 네온 좀 켜 줘."),

            new("N01","소파에 앉기",Preference,90,Sofa,3),
            new("N02","피자 먹기",Preference,20,Pizza,2),
            new("N10","후드티 입기",Reaction,600,Sofa,1, m => m.State.Active(Signal.ColdWind) && m.State.FreeHoodie,
                "추워. 이거 좀 빌려 입어야겠다."),
            new("N11","추워하기",Reaction,300,Sofa,1, m => m.State.Active(Signal.ColdWind) &&
                m.State.Hoodie == HoodieOwner.Jamie && m.State.Now >= m.State.ShiverAt,"여기 있던 후드티 어디 갔지?"),
            new("N12","후드티 벗기",Reaction,500,Sofa,1, m => !m.State.Active(Signal.ColdWind) &&
                m.State.Hoodie == HoodieOwner.Noah && m.State.Now >= m.State.WarmSince + 5 * Minute,"이제 좀 덥네."),
            new("N20","비어퐁 참가",Appointment,900,Pong,8, m => m.State.Called == Noah,pulse:Signal.PongCall),
            new("N30","앉아서 사진",Reaction,700,Here,3, pulse:Signal.Photo),

            new("M01","라운드 진행",Appointment,900,Pong,8, m => m.State.Now >= m.State.RoundAt,next:"M02"),
            new("M02","다음 사람 호출",Child,0,Pong,1, line:"○○, 네 차례야!",parent:"M01",next:"M03"),
            new("M03","심판 보기",Child,0,Pong,7, line:"다음 사람 준비!",parent:"M01"),
            new("M10","건배",Reaction,650,Here,1, line:"이 노래 나오면 건배지!",pulse:Signal.FastSong),
            new("M11","공 줍기",Reaction,600,Ball,2, m => m.State.Active(Signal.BallDropped),"어디 굴러갔어?"),
            new("M12","칠판 확인",Reaction,300,Board,1, line:"누가 순서 바꿨어? 뭐 상관없지.",pulse:Signal.BoardChanged),
            new("M13","사진 참여",Reaction,700,Neon,3, line:"나도 껴!",pulse:Signal.Photo),
            new("M30","테이블 근처 대기",Preference,70,Spectator,3),
            new("M31","무리에 끼기",Preference,60,Crowd,3),
            new("M32","음료 챙기기",Preference,20,Kitchen,2)
        };

        static readonly Dictionary<string, PartyAction> ById = new();
        static PartyActions()
        {
            foreach (var row in Rows) ById.Add(row.Id, row);
        }
        public static PartyAction Get(string id) => ById[id];

        public static PartyAction Choose(PartySimulationManager manager, Guest who)
        {
            PartyAction winner = null;
            int best = -1;
            foreach (var row in Rows)
            {
                if (row.Actor != who || row.Kind == Child) continue;
                if (row.Pulse.HasValue && !manager.State.Available(row.Pulse.Value, who)) continue;
                if (row.Condition != null && !row.Condition(manager)) continue;
                int score = row.Priority + (row.Id == "J63" ? 20 * manager.State.Drunkenness : 0);
                if (score > best || (score == best && string.CompareOrdinal(row.Id, winner.Id) < 0))
                {
                    winner = row;
                    best = score;
                }
            }
            return winner;
        }
    }
}

using System.Collections.Generic;
using static HouseParty.Place;

namespace HouseParty
{
    public enum Place
    {
        Here, Hall, Kitchen, Pong, Neon, Hoodie, Sofa, Stairs, Closet, Rest, Guard, Phone, Outside, Hallway, DJ, Switch, Bedroom, Door, TableSide, Board, Waiting, PhotoEdge
    }

    public sealed class PartyAction
    {
        public readonly string Id, Title, Parent, Line;
        public readonly Place Place;
        public readonly int Minutes;
        public readonly bool Idle;

        public PartyAction(string id, string title, Place place, int minutes, string line,
            string parent = null, bool idle = false)
        {
            Id = id;
            Title = title;
            Place = place;
            Minutes = minutes;
            Line = line;
            Parent = parent;
            Idle = idle;
        }
    }

    // 관찰판 05. Preferences have no deadline. Variable waits use their own exit conditions.
    public static class PartyActions
    {
        public static readonly PartyAction[] Rows =
        {
            new("J01", "손님맞이", Hall, 5, null),
            new("J10", "칵테일 루틴", Here, 0, null),
            new("J11", "작업대로 이동", Kitchen, 1, null, "J10"),
            new("J12", "칵테일 만들기", Kitchen, 3, "정각마다 한 잔씩! 이번 건 내가 만들게.", "J10"),
            new("J13", "마시기", Kitchen, 1, null, "J10"),
            new("J14", "건배 한 모금", Here, 1, "건배!"),
            new("J20", "비어퐁 참가", Pong, 8, "내 차례지?"),
            new("J30", "흘리기", Here, 1, "아, 흰 티에 다 튀었잖아!"),
            new("J40", "사진 참여", Neon, 1, "나 여기 설게! 흰 티 잘 나와?"),
            new("J41", "후드티로 가리기", Hoodie, 4, "잠깐만, 이거 하나 걸치고 찍자."),
            new("J42", "후드티 반납", Sofa, 1, "아, 덥다. 잠깐 빌렸어!", "J41"),
            new("J50", "맡겨 둔 옷 찾기", Stairs, 1, "나 딜런 방에 티 하나 놔뒀어. 금방 갈아입고 올게!"),
            new("J51", "차단당함", Here, 1, "왜 그래? 내 옷만 꺼내면 되는데.", "J50"),
            new("J52", "행주로 눌러 닦기", Kitchen, 2, "안 지워지네. 이번엔 뒤에 설게.", "J50"),
            new("J53", "딜런 방 옷장으로", Closet, 2, "내 티, 여기 걸어 뒀는데…", "J50"),
            new("J54", "옷장 열기", Closet, 1, "잠깐, 이게 뭐야… 여기 사람 있어요!", "J50"),
            new("J60", "주방에서 손님 챙기기", Kitchen, 0, null, idle: true),
            new("J61", "파티 구경", Hall, 0, null, idle: true),
            new("J64", "휴대폰 소리 반응", Here, 0, "잠깐, 이거 걔 폰 소리잖아?"),
            new("J70", "만취해서 잠들기", Rest, 0, "미안… 나 잠깐만 누울게."),
            new("J71", "비틀거리기", Here, 1, "나 한 잔만 더 마시면 진짜 뻗을 것 같아."),
            new("D01", "계단 지키기", Guard, 0, null, idle: true),
            new("D02", "손님맞이 (집주인)", Guard, 5, "한 명은 벌써 위에서 자. 우리끼리 먼저 놀자."),
            new("D10", "계단 차단", Here, 0, "위에 애 자잖아. 다른 거 하고 놀아."),
            new("D20", "비어퐁 첫 투구", Pong, 8, null),
            new("D30", "내 휴대폰 가로채기", Phone, 1, "잠깐, 그 폰은 내가 챙길게."),
            new("D31", "뒷문 밖에 폰 숨기기", Outside, 15, null, "D30"),
            new("D40", "계단 옆에서 사진 찍기", Guard, 1, "난 여기 끝에 설게. 다 보이지?"),
            new("D50", "옷장 앞 지키기", Closet, 15, "내가 가서 확인할게. 다들 여기 있어."),
            new("D51", "옷장 앞 차단", Here, 0, "쉿, 내가 알아서 할게. 먼저 내려가 있어.", "D50"),
            new("D61", "첫 방문 안내", Here, 0, "위에 애 자고 있어. 깨우지 말자."),
            new("D70", "복도에서 담요 가져오기", Hallway, 3, "내가 가져다줄게. 여기 있어.", "D10"),
            new("S01", "곡 고르기", DJ, 0, null, idle: true),
            new("S02", "셀카 찍기", DJ, 0, null, idle: true),
            new("S03", "단체사진 예고", Here, 0, "열한 시에 다 같이 사진 찍자!", idle: true),
            new("S10", "음악 다시 켜기", DJ, 2, "어? 음악이 왜 끊겼지?"),
            new("S11", "춤추기", Here, 2, null),
            new("S20", "네온 끄기", Switch, 1, "아직 일러. 열한 시부터 찍자!"),
            new("S30", "단체사진", Here, 0, null),
            new("S31", "모으고 기다리기", Neon, 8, "다들 모여! 네온 앞에서 한 장 찍자.", "S30"),
            new("S32", "촬영", Neon, 2, "여기 봐. 하나, 둘…", "S30"),
            new("S40", "비어퐁 참가", Pong, 8, null),
            new("S50", "네온 힌트", Here, 0, "곧 자정이야. 마지막 사진 찍을 사람?"),
            new("S60", "음악을 듣고 친구 찾기", Stairs, 1, "위에서 음악 나오네? 깼나 봐."),
            new("S61", "수색을 접고 복귀", DJ, 1, "알았어, 조용히 할게.", "S60"),
            new("S62", "빈 침대 확인 후 듣기", Bedroom, 2, "어? 침대에 아무도 없네.", "S60"),
            new("S63", "소리가 난 옷장 열기", Closet, 1, "잠깐, 옷장 안에서 났어. 괜찮아? … 여기 사람 있어요!", "S60"),
            new("N01", "소파에 앉기", Sofa, 0, null, idle: true),
            new("N02", "피자 먹기", Sofa, 0, null, idle: true),
            new("N10", "후드티 입기", Sofa, 1, "바람이 차네. 후드티 좀 빌릴게."),
            new("N11", "추워하기", Here, 0, "여기 있던 후드티 어디 갔지?"),
            new("N12", "후드티 벗기", Sofa, 1, "이제 좀 덥네."),
            new("N20", "비어퐁 참가", Pong, 8, null),
            new("N30", "앉아서 사진", Sofa, 1, "난 여기 앉아서 찍을래."),
            new("N40", "담요 찾으러 가기", Stairs, 1, "너무 춥다. 위에서 담요 좀 가져올게."),
            new("N41", "담요 받고 돌아오기", Here, 3, "고마워. 이거면 되겠다.", "N40"),
            new("N42", "딜런 방으로", Closet, 2, "지난번에 여기서 꺼냈는데…", "N40"),
            new("N43", "담요 찾다 옷장 열기", Closet, 1, "담요가 어디… 어? 여기 사람 있어요!", "N40"),
            new("M01", "라운드 진행", Here, 0, null),
            new("M02", "다음 두 명 호출", Pong, 1, "자는 애는 패스! 이번 판은 연습이야.", "M01"),
            new("M03", "심판 또는 선수", Pong, 7, null, "M01"),
            new("M10", "건배", Here, 1, "이 노래엔 건배 한 번 해야지!"),
            new("M11", "공 쫓아가기", Door, 2, "어어, 공!"),
            new("M12", "칠판 확인", Here, 0, "순서 바뀌었네? 칠판대로 간다!"),
            new("M13", "사진 참여", Neon, 1, null),
            new("M30", "탁구대 옆 대기", TableSide, 0, null, idle: true),
            new("M31", "첫 대진 확인", Board, 0, null, idle: true),
            new("M32", "마지막 공 안내", Here, 0, "남은 공 하나야. 뒷문 잘 닫아 놔!", idle: true),
            new("M20", "여분 공 가지러 가기", Waiting, 2, "마지막 공인데! 위층 옷장에 더 있지?", "M11"),
            new("M21", "계단 앞에서 기다리기", Waiting, 0, null, "M20"),
            new("M22", "옷장까지 이동", Closet, 2, null, "M20"),
            new("M23", "새 공을 꺼내려 문 열기", Closet, 1, "공 한 통만 꺼내고… 어?", "M20"),
        };

        static readonly Dictionary<string, PartyAction> ById = new();
        static PartyActions()
        {
            foreach (var row in Rows) ById.Add(row.Id, row);
        }
        public static PartyAction Get(string id) => ById[id];
    }
}

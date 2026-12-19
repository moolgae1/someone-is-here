using UnityEditor;
using UnityEngine;
using System.Linq;
using System.Text;

namespace HouseParty.Editor
{
    [CustomEditor(typeof(PartySimulationManager))]
    public sealed class PartySimulationManagerEditor : UnityEditor.Editor
    {
        int first, second = 1;
        bool references;
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        [MenuItem("Tools/House Party/테이블 및 씬 연결 검사")]
        static void CheckTables()
        {
            var manager = Object.FindAnyObjectByType<PartySimulationManager>();
            if (!manager) throw new MissingReferenceException("PartySimulationManager가 있는 씬을 열어 주세요.");
            var data = PartyActions.Load();
            var report = new StringBuilder();
            int frames = 0;
            foreach (var actor in data.Actors)
            {
                if (actor.Id == "Me")
                {
                    var ghost = Object.FindAnyObjectByType<PlayerFloorSwitcher>();
                    if (!ghost || !ghost.GetComponent<PlayerMove>() || !ghost.GetComponent<SpriteRenderer>())
                        throw new MissingReferenceException("유령의 이동 및 층 전환 컴포넌트를 확인하세요.");
                }
                else
                {
                    var id = System.Enum.Parse<Guest>(actor.Id);
                    var npc = manager[id];
                    if (!npc || npc.identity != id || !npc.GetComponent<SpriteRenderer>())
                        throw new MissingReferenceException(actor.Name + "의 NPC 연결을 확인하세요.");
                }
                frames += PartySprite.ValidateAtlas(actor, data);
                report.AppendLine($"{actor.Name}  {actor.Role}  [{actor.SpriteId}]");
            }
            foreach (var obj in data.Objects)
            {
                var anchor = manager.Map.InteractionAnchor(obj.Anchor);
                if (!anchor || obj.Id == "O13" && !manager.Map.Stairs_2F)
                    throw new MissingReferenceException($"{obj.Id} / {obj.Anchor}");
                string link = obj.Anchor;
                if (!string.IsNullOrEmpty(obj.TargetAnchor))
                {
                    if (!manager.Map.InteractionAnchor(obj.TargetAnchor))
                        throw new MissingReferenceException($"{obj.Id} / {obj.TargetAnchor}");
                    link += " → " + obj.TargetAnchor;
                }
                report.AppendLine($"{obj.Id} {obj.Title}  {obj.Command}  [{link}]  {string.Join(", ", obj.ActionIds)}");
            }
            Debug.Log($"행동 {data.Actions.Length}개 (활성 {data.Actions.Count(a => a.Enabled)}개), " +
                $"오브젝트 {data.Objects.Length}개, 기로 {data.Forks.Length}개, 엔딩 {data.Endings.Length}개, " +
                $"스프라이트 {frames}프레임 연결 확인\n{report}", manager);
        }

        public override void OnInspectorGUI()
        {
            var m = (PartySimulationManager)target;
            var s = m.State;
            if (GUILayout.Button("테이블 및 씬 연결 검사")) CheckTables();
            if (!Application.isPlaying || s == null) { DrawDefaultInspector(); return; }
            EditorGUILayout.LabelField($"{s.Clock}   ·   {m.Loop}회차   ·   엔딩 {s.Ending}", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(m.Paused ? "계속" : "정지")) m.Paused = !m.Paused;
                if (GUILayout.Button("1분 진행")) m.AdvanceMinutes(1);
                if (GUILayout.Button("새 회차")) { m.Restart(); return; }
            }
            if (s.Asleep) EditorGUILayout.HelpBox("제이미 수면 · E2, E3, E4 가능", MessageType.Info);
            foreach (Guest g in System.Enum.GetValues(typeof(Guest)))
            {
                var npc = m[g];
                string title = string.IsNullOrEmpty(npc.ActionId) ? "" : PartyActions.Get(npc.ActionId).Title;
                EditorGUILayout.LabelField($"{PartyState.NameOf((PongPlayer)g)}  {npc.Floor}층   {npc.ActionId}  {title}" +
                    (npc.Moving ? "  · 이동" : ""));
            }
            EditorGUILayout.LabelField($"계단 {(m.CanBlockStairs ? "차단" : "통과")}   옷장 {(m.ClosetGuarded ? "감시" : "비어 있음")}   기로 {s.Forks}");
            EditorGUILayout.LabelField($"취기 {s.Drunkenness}   얼룩 {s.Stained}   물기 {s.Wet}   후드티 {m.HoodieStatus}");
            int Left(int until) => Mathf.Max(0, until - s.Now);
            EditorGUILayout.LabelField($"바람 {s.ColdMinutes}분   담요 {m.BlanketStatus}   창문 {(s.WindowOpen ? "열림" : "닫힘")}");
            EditorGUILayout.LabelField($"재촬영 {Left(s.PhotoAt)}분   수색 {Left(s.JessRetryAt)}분   듣기 {Left(s.ListenUntil)}분");
            EditorGUILayout.LabelField($"펀치 {m.PunchStatus}   위층 음악 {s.Active(Signal.UpstairsMusic)}");
            EditorGUILayout.LabelField($"공 {s.Ball}   ·   {s.Schedule}");
            if (s.Round) EditorGUILayout.LabelField($"진행 중  {PartyState.NameOf(s.First)} / {PartyState.NameOf(s.SecondPlayer)} {(s.Practice ? "연습" : "")}");
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("유령 조작", EditorStyles.boldLabel);
            bool Button(string title, bool enabled = true)
            {
                using (new EditorGUI.DisabledScope(!enabled || s.Ended)) return GUILayout.Button(title);
            }
            if (Button(s.Active(Signal.ColdWind) ? "O01  선풍기 → 벽" : "O01  선풍기 → 소파")) m.SetColdWind(!s.Active(Signal.ColdWind));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (Button($"O02  신나는 곡 {s.FastSongsLeft}/{PartyState.Rules.FastSongLimit}", m.CanSkip)) m.SkipSong();
                if (Button(s.Active(Signal.SpeakerOff) ? "O03  꺼짐" : "O03  스피커 끄기", !s.Active(Signal.SpeakerOff))) m.SetSpeakerOff(true);
            }
            if (Button($"O04  술병 기울이기 {(s.BottleUsed ? 0 : 1)}/1", m.CanStrengthen)) m.StrengthenPunch();
            if (Button(s.Active(Signal.NeonOn) ? "O05  네온 켜짐" : "O05  네온 켜기", m.CanNeon)) m.SetNeon(true);
            var names = new string[6];
            for (int i = 0; i < 6; i++) names[i] = $"{i + 1} {PartyState.NameOf(s.Board[i])}";
            for (int i = 0; i < 6; i += 2)
                EditorGUILayout.LabelField($"{names[i]}   /   {names[i+1]}    {(s.NextPlayer == i ? "◀ 다음" : "")}");
            using (new EditorGUILayout.HorizontalScope())
            {
                first = EditorGUILayout.Popup(first, names);
                second = EditorGUILayout.Popup(second, names);
                if (Button("O06  교환", first != second)) m.SwapBoard(first, second);
            }
            if (Button("O07  탁구공 굴리기", m.CanRoll)) m.RollBall();
            if (Button(s.PhoneUsed ? "O08  회수 완료 0/1" : s.Active(Signal.PhoneBuzz) ? "O08  진동 중" : "O08  휴대폰 진동 1/1", m.CanBuzz)) m.BuzzPhone();
            if (Button(s.Active(Signal.RecordPlaying) ? "O09  레코드 정지" : "O09  레코드 재생")) m.SetRecordPlaying(!s.Active(Signal.RecordPlaying));
            if (Button("O10  옷장 흔들기", m.CanShake)) m.ShakeCloset();
            EditorGUILayout.LabelField($"옷걸이 {m.HangerStatus}");
            if (Button(s.WindowOpen ? "O18  창문 닫기" : "O18  창문 열기")) m.ToggleWindow();
            references = EditorGUILayout.Foldout(references, "씬 참조 및 관찰 속도");
            if (references) DrawDefaultInspector();
        }
    }
}

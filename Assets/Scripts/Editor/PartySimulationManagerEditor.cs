using UnityEditor;
using UnityEngine;

namespace HouseParty.Editor
{
    [CustomEditor(typeof(PartySimulationManager))]
    public sealed class PartySimulationManagerEditor : UnityEditor.Editor
    {
        int first, second = 1;
        bool references;
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            var m = (PartySimulationManager)target;
            var s = m.State;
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
            EditorGUILayout.LabelField($"찬바람 {s.ColdMinutes}분   담요 {s.HasBlanket}   재시도 {Left(s.BlanketRetryAt)}분");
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
                if (Button($"O02  신나는 곡 {s.FastSongsLeft}/2", m.CanSkip)) m.SkipSong();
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
            using (new EditorGUILayout.HorizontalScope())
            {
                if (Button(s.BackDoorOpen ? "O14  뒷문 닫기" : "O14  뒷문 열기")) m.ToggleBackDoor();
                if (Button("공 되돌리기", m.CanRecover)) m.ReturnBall();
            }
            references = EditorGUILayout.Foldout(references, "씬 참조 및 관찰 속도");
            if (references) DrawDefaultInspector();
        }
    }
}

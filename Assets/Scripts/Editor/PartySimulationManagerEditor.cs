using UnityEditor;
using UnityEngine;

namespace HouseParty.Editor
{
    [CustomEditor(typeof(PartySimulationManager))]
    public sealed class PartySimulationManagerEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            var manager = (PartySimulationManager)target;
            DrawDefaultInspector();
            if (!Application.isPlaying || manager.State == null) return;

            var state = manager.State;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(state.Ended ? "옷장 엔딩" : state.Clock, EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"취기 {state.Drunkenness}   젖음 {state.Wet}   후드티 {state.Hoodie}");
            foreach (Guest guest in System.Enum.GetValues(typeof(Guest)))
            {
                var npc = manager[guest];
                EditorGUILayout.LabelField(guest.ToString(),
                    $"{npc.ActionId}   {npc.Floor}층   {(npc.Moving ? "이동 중" : PartyActions.Get(npc.ActionId).Title)}");
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(manager.Paused ? "계속" : "일시 정지")) manager.Paused = !manager.Paused;
                if (GUILayout.Button("1분 진행")) manager.Advance(60);
                if (GUILayout.Button("21시부터 다시 시작")) { manager.Restart(); return; }
            }

            EditorGUILayout.LabelField("자극 테스트", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(state.Ended))
            {
                manager.SetColdWind(EditorGUILayout.Toggle("소파 쪽 찬바람", state.Active(Signal.ColdWind)));
                manager.SetSpeakerOff(EditorGUILayout.Toggle("스피커 꺼짐", state.Active(Signal.SpeakerOff)));
                manager.SetRecordPlaying(EditorGUILayout.Toggle("레코드 재생", state.Active(Signal.RecordPlaying)));
                manager.SetNeon(EditorGUILayout.Toggle("네온 켜짐", state.Active(Signal.NeonOn)));
                state.StrongPunch = EditorGUILayout.Toggle("독한 펀치", state.StrongPunch);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("신나는 곡")) manager.SkipSong();
                    using (new EditorGUI.DisabledScope(!state.PhonePresent))
                        if (GUILayout.Button("휴대폰 진동")) manager.BuzzPhone();
                }
                if (GUILayout.Button("탁구공 떨어뜨리기"))
                    manager.DropBall((Vector2)manager.Map.BeerPongTable.position + new Vector2(2, -2));
                if (GUILayout.Button("칠판 변경  딜런 → 노아 → 제이미 → 제스"))
                    manager.ChangeBoard(Guest.Dylan, Guest.Noah, Guest.Jamie, Guest.Jess);
            }
        }
    }
}

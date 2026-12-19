using UnityEngine;

namespace HouseParty
{
    public sealed partial class PartySimulationManager
    {
        [SerializeField] Texture2D hudAtlas;
        GUIStyle small, floorName;
        bool statusOpen, menuOpen, wasPaused, muted;
        float savedVolume;
        static readonly Color Wine = new Color32(47, 27, 42, 255);
        static readonly Color Paper = new Color32(255, 252, 244, 255);
        static readonly Color Gold = new Color32(255, 239, 144, 255);

        void OpenMenu()
        {
            wasPaused = Paused;
            Paused = menuOpen = true;
            notebook = boardOpen = statusOpen = false;
        }

        void CloseMenu()
        {
            if (!menuOpen) return;
            menuOpen = false;
            Paused = wasPaused;
        }

        void ToggleNotebook()
        {
            CloseMenu();
            boardOpen = statusOpen = false;
            notebook = !notebook;
        }

        static void Fill(Rect r, Color c) =>
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, c, 0, 0);

        // The artwork uses a 3840 × 2160 reference. Only sample its upper 172 pixels.
        void DrawHud(float w, float h)
        {
            small ??= new GUIStyle(label) { fontSize = 11, normal = { textColor = Paper } };
            floorName ??= new GUIStyle(small) { fontStyle = FontStyle.Bold, normal = { textColor = Color.black } };
            Fill(new Rect(0, 0, w, 43), Wine);
            Fill(new Rect(0, h - 43, w, 43), Wine);
            void Strip(float x, float from, float width)
            {
                GUI.DrawTextureWithTexCoords(new Rect(x, 0, width / 4, 43), hudAtlas,
                    new Rect(from / 3840, 1f - 172f / 2160, width / 3840, 172f / 2160));
            }
            Strip(0, 0, 468);
            Strip(w - 192, 3072, 768);
            if (Floor == 2)
            {
                var location = new Rect(49, 12, 56, 19);
                Fill(location, Paper);
                GUI.Label(location, "2층 침실", floorName);
            }

            // Keep story actions on the other floor visible when the speech bubble is hidden.
            if (!menuOpen && !notebook && !boardOpen && !State.Ended)
            {
                string events = "";
                foreach (var guest in guests)
                {
                    if (guest.Floor == Floor || guest.Free || guest.InPong || guest.ActionId is "J01" or "D02") continue;
                    if (events.Length > 0) events += "     ";
                    events += PartyState.NameOf((PongPlayer)guest.identity) + " · " + guest.Action.Title;
                }
                if (events.Length > 0) GUI.Label(new Rect(120, 2, w - 320, 39), events, small);
            }

            // Clock on the blank left tile. Its details replace the old always-on debug text.
            Fill(new Rect(16, 15, 14, 12), Wine);
            Fill(new Rect(18, 13, 10, 16), Wine);
            Fill(new Rect(15, 18, 16, 6), Wine);
            Fill(new Rect(18, 16, 10, 10), Gold);
            Fill(new Rect(17, 18, 12, 6), Gold);
            Fill(new Rect(20, 15, 6, 12), Gold);
            Fill(new Rect(22, 16, 2, 7), Wine);
            Fill(new Rect(23, 21, 4, 2), Wine);

            bool Hit(Rect rect)
            {
                if (rect.Contains(Event.current.mousePosition))
                    Fill(rect, new Color(1, .83f, .3f, .16f));
                return GUI.Button(rect, GUIContent.none, GUIStyle.none);
            }
            if (Hit(new Rect(6, 6, 36, 31)))
            {
                CloseMenu();
                notebook = boardOpen = false;
                statusOpen = !statusOpen;
            }
            if (Hit(new Rect(w - 187, 6, 68, 31))) ToggleNotebook();
            if (Hit(new Rect(w - 118, 6, 34, 31)))
            {
                if (!muted) savedVolume = AudioListener.volume;
                muted = !muted;
                AudioListener.volume = muted ? 0 : savedVolume;
                Notice(muted ? "소리 끔" : "소리 켬");
            }
            if (muted)
                for (int j = 0; j < 8; j++)
                    Fill(new Rect(w - 110 + 2*j, 27 - 2*j, 4, 3), new Color32(205, 57, 79, 255));
            if (Hit(new Rect(w - 82, 6, 34, 31)))
            {
#if UNITY_EDITOR
                var window = UnityEditor.EditorWindow.focusedWindow;
                if (window && window.GetType().Name == "GameView") window.maximized = !window.maximized;
#else
                Screen.fullScreen = !Screen.fullScreen;
#endif
            }
            if (Hit(new Rect(w - 46, 6, 34, 31)))
            {
                if (menuOpen) CloseMenu();
                else OpenMenu();
            }

            GUI.Label(new Rect(8, h - 43, 102, 43), $"{Loop}회차    {State.Clock}", small);
            string hint = menuOpen || boardOpen || notebook ? "Esc  닫기" :
                selected == 0 ? "WASD / 방향키 이동" : $"Space   {Prompt}" + (nearby.Count > 1 ? "     Tab  다른 조작" : "");
            if (State.Listening) hint += $"    ·    제스가 듣는 중  {State.ListenUntil - Now}분";
            if (Time.time < noticeUntil) hint = notice;
            if (State.Ended) hint = $"{State.Ending}   {LastDialogue}     Enter  새 회차";
            GUI.Label(new Rect(114, h - 43, w - 228, 43), hint, small);

            if (statusOpen)
            {
                Fill(new Rect(8, 44, 198, 149), Wine);
                GUI.Label(new Rect(10, 49, 194, 20), $"남은 곡 {State.FastSongsLeft}   술병 {(State.BottleUsed ? 0 : 1)}   폰 {(State.PhoneUsed ? 0 : 1)}", small);
                int y = 70;
                foreach (var npc in guests)
                {
                    GUI.Label(new Rect(10, y, 194, 22), $"{PartyState.NameOf((PongPlayer)npc.identity)}    {npc.Floor}층    {npc.Action?.Title}", small);
                    y += 23;
                }
            }
            if (!menuOpen) return;
            var box = new Rect(w / 2 - 144, h / 2 - 78, 288, 156);
            Fill(box, Color.black);
            Fill(new Rect(box.x + 3, box.y + 3, 282, 150), Wine);
            GUI.Label(new Rect(box.x, box.y + 10, 288, 28), "일시정지", label);
            GUI.Label(new Rect(box.x, box.y + 38, 288, 54), "WASD / 방향키  이동     Space  조작\nTab  대상 전환     H  기억 노트", small);
            if (GUI.Button(new Rect(box.x + 20, box.y + 100, 119, 35), "계속하기", button)) CloseMenu();
            if (GUI.Button(new Rect(box.x + 149, box.y + 100, 119, 35), "기억 노트", button)) ToggleNotebook();
        }
    }
}

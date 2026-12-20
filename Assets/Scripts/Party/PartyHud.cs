using UnityEngine;
using UnityEngine.SceneManagement;

namespace HouseParty
{
    public sealed partial class PartySimulationManager
    {
        [SerializeField] Texture2D hudAtlas;
        GUIStyle small, floorName;
        bool statusOpen, menuOpen, wasPaused, muted, confirmTitle, confirmRetry, loadingTitle;
        float savedVolume;
        static readonly Color Wine = new Color32(47, 27, 42, 255);
        static readonly Color Paper = new Color32(255, 252, 244, 255);
        static readonly Color Gold = new Color32(255, 239, 144, 255);

        void OpenMenu()
        {
            wasPaused = paused;
            Paused = menuOpen = true;
            notebook = boardOpen = statusOpen = false;
        }

        void CloseMenu()
        {
            if (!menuOpen) return;
            menuOpen = confirmTitle = confirmRetry = false;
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

        // ---- Round card look in the HUD's own wine and gold: soft corners, a raised button, a round font.
        static readonly Color Ink = new Color32(26, 13, 24, 255);
        static readonly Color Plum = new Color32(66, 38, 58, 255);
        static readonly Color Peach = new Color32(255, 186, 150, 255);
        static readonly Color Amber = new Color32(255, 208, 92, 255);
        static readonly Color AmberDeep = new Color32(190, 122, 44, 255);
        static readonly Color Ash = new Color32(118, 100, 114, 255);
        static readonly Color AshDeep = new Color32(84, 68, 82, 255);
        // Falls back to the old HUD font if the asset is missing.
        Font RoundFont => PartyFont.Round ? PartyFont.Round : observationFont;

        static void Round(Rect r, Color c, float radius) =>
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, radius);

        static Rect Grow(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + 2 * by, r.height + 2 * by);

        // How solid card backgrounds are. Lower shows more of the room behind.
        const float PanelAlpha = .80f, BackdropAlpha = .22f;
        static readonly Color Backdrop = new Color(.06f, .03f, .06f, BackdropAlpha);

        // The outline is drawn as a ring so the see-through body is not darkened by it.
        static void Panel(Rect r, float radius = 20)
        {
            var outline = Grow(r, 4);
            GUI.DrawTexture(outline, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Ink, 4, radius + 4);
            Round(r, new Color(Plum.r, Plum.g, Plum.b, PanelAlpha), radius);
        }

        GUIStyle chunkyText;
        // A raised button: outline, darker lip underneath, bright face. Grey when it cannot be pressed.
        bool Chunky(Rect r, string text, bool live, int size = 16)
        {
            chunkyText ??= new GUIStyle(label) { font = RoundFont, fontStyle = FontStyle.Normal, wordWrap = false };
            chunkyText.fontSize = size;
            bool hover = live && r.Contains(Event.current.mousePosition);
            Round(Grow(new Rect(r.x, r.y, r.width, r.height + 4), 3), Ink, 15);
            Round(new Rect(r.x, r.y + 4, r.width, r.height), live ? AmberDeep : AshDeep, 12);
            var face = new Rect(r.x, r.y + (hover ? 1 : 0), r.width, r.height);
            Round(face, live ? Amber : Ash, 12);
            chunkyText.normal.textColor = live ? Ink : new Color32(206, 194, 204, 255);
            GUI.Label(face, text, chunkyText);
            bool pressed = GUI.Button(Grow(r, 3), GUIContent.none, GUIStyle.none) && live;
            if (pressed) Sfx("ui_click");
            return pressed;
        }

        bool CloseButton(Vector2 center)
        {
            var r = new Rect(center.x - 13, center.y - 13, 26, 26);
            Round(Grow(r, 3), Ink, 16);
            Round(r, Gold, 13);
            chunkyText ??= new GUIStyle(label) { font = RoundFont, fontStyle = FontStyle.Normal, wordWrap = false };
            chunkyText.fontSize = 15;
            chunkyText.normal.textColor = Ink;
            GUI.Label(r, "X", chunkyText);
            bool closed = GUI.Button(Grow(r, 3), GUIContent.none, GUIStyle.none);
            if (closed) Sfx("ui_back");
            return closed;
        }

        // The artwork uses a 3840 × 2160 reference. Only sample its upper 172 pixels.
        void DrawHud(float w, float h)
        {
            if (loadingTitle)
            {
                Fill(new Rect(0, 0, w, h), Wine);
                return;
            }
            small ??= new GUIStyle(label) { fontSize = 11, normal = { textColor = Paper } };
            floorName ??= new GUIStyle(small) { normal = { textColor = Color.black } };
            if (InCinematic) return;
            // The bars above and below the room are plain black.
            Fill(new Rect(0, 0, w, 43), Color.black);
            Fill(new Rect(0, h - 43, w, 43), Color.black);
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
                    events += PartyState.NameOf((PongPlayer)guest.identity) + "   " + guest.Action.Title;
                }
                // Left of the clock, which sits in the middle of the bar.
                if (events.Length > 0) GUI.Label(new Rect(120, 2, w / 2 - 230, 39), events, small);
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
            if (!confirmTitle && Hit(new Rect(6, 6, 36, 31)))
            {
                CloseMenu();
                notebook = boardOpen = false;
                statusOpen = !statusOpen;
            }
            if (!confirmTitle && Hit(new Rect(w - 187, 6, 68, 31))) ToggleNotebook();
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

            if (Floor == 2 && State.Active(Signal.RecordPlaying) && !State.Ended)
                GUI.Label(new Rect(w - 104, h - 43, 96, 43), "레코드 재생 중", small);
            string hint = menuOpen || boardOpen || notebook ? "Esc  닫기" :
                popup != 0 ? "Space  버튼 누르기     Esc  닫기" :
                selected == 0 ? "WASD / 방향키 이동" : $"Space   {Prompt}" + (selected == 13 ? "" : " 살피기") + (nearby.Count > 1 ? "     Tab  다른 물건" : "");
            if (State.Listening) hint += $"         제스가 듣는 중  {State.ListenUntil - Now}분";
            if (Time.time < noticeUntil) hint = notice;
            if (State.Ended) hint = $"{State.Ending}   {LastDialogue}     Enter  새 회차    Esc  메뉴";
            GUI.Label(new Rect(114, h - 43, w - 228, 43), hint, small);

            if (statusOpen)
            {
                var panel = new Rect(12, 52, 214, 196);
                Panel(panel, 16);
                CardStyles();
                cardButton.normal.textColor = Gold;
                GUI.Label(new Rect(panel.x + 14, panel.y + 10, 190, 18), "지금 이 집", cardButton);
                small.alignment = TextAnchor.MiddleLeft;
                GUI.Label(new Rect(panel.x + 14, panel.y + 30, 190, 20), $"남은 곡 {State.FastSongsLeft}    술병 {(State.BottleUsed ? 0 : 1)}    휴대폰 {(State.PhoneUsed ? 0 : 1)}", small);
                GUI.Label(new Rect(panel.x + 14, panel.y + 50, 190, 20), $"취기 {State.Drunkenness}    열기 {State.Heat}    추위 {State.Cold}", small);
                int y = (int)panel.y + 74;
                foreach (var npc in guests)
                {
                    GUI.Label(new Rect(panel.x + 14, y, 190, 22), $"{PartyState.NameOf((PongPlayer)npc.identity)}   {npc.Floor}층   {npc.Action?.Title}", small);
                    y += 23;
                }
                small.alignment = TextAnchor.MiddleCenter;
            }
            if (!menuOpen) return;
            Fill(new Rect(0, 43, w, h - 86), Backdrop);
            var box = new Rect(w / 2 - 150, h / 2 - 132, 300, 264);
            Panel(box);
            CardStyles();
            cardTitle.normal.textColor = Gold;
            cardTitle.alignment = TextAnchor.MiddleCenter;
            if (confirmTitle)
            {
                GUI.Label(new Rect(box.x, box.y + 18, box.width, 32), "타이틀로 돌아갈까요?", cardTitle);
                cardTitle.alignment = TextAnchor.MiddleLeft;
                GUI.Label(new Rect(box.x + 20, box.y + 62, box.width - 40, 60),
                    "이번 회차의 진행은 종료됩니다.\n발견한 엔딩은 기록에 남습니다.", small);
                if (Chunky(new Rect(box.x + 22, box.yMax - 62, 120, 34), "취소", true)) confirmTitle = false;
                if (Chunky(new Rect(box.xMax - 142, box.yMax - 62, 120, 34), "돌아가기", true))
                {
                    loadingTitle = true;
                    SceneManager.LoadSceneAsync("Title");
                }
                return;
            }
            GUI.Label(new Rect(box.x, box.y + 14, box.width, 32), State.Ended ? "회차 종료" : "일시정지", cardTitle);
            cardTitle.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(box.x + 20, box.y + 50, box.width - 40, 44), "WASD / 방향키  이동     Space  살피기\nTab  다른 물건     H  기억 노트", small);
            if (Chunky(new Rect(box.x + 22, box.y + 104, 120, 34), State.Ended ? "새 회차" : "계속하기", true))
            {
                if (State.Ended) Restart();
                else CloseMenu();
            }
            if (Chunky(new Rect(box.xMax - 142, box.y + 104, 120, 34), "기억 노트", true)) ToggleNotebook();
            // Back to 21:00 of this same night. Asks once more before throwing the night away.
            if (!State.Ended && Chunky(new Rect(box.x + 22, box.y + 156, box.width - 44, 34),
                    confirmRetry ? "정말 21:00으로? 한 번 더 누르기" : "이 회차 다시 하기", true, confirmRetry ? 13 : 16))
            {
                if (confirmRetry) RetryLoop();
                else confirmRetry = true;
            }
            if (Chunky(new Rect(box.x + 22, box.y + 208, box.width - 44, 34), "타이틀로 돌아가기", true)) confirmTitle = true;
        }

        /// <summary>Start the current night over without counting a new loop.</summary>
        public void RetryLoop()
        {
            Loop--;
            Restart();
            CloseMenu();
            paused = false;
            held = false;
            Notice("이 회차를 21:00부터 다시 시작한다.");
        }
    }
}

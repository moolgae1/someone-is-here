using UnityEngine;
using UnityEngine.InputSystem;
using static HouseParty.Guest;

namespace HouseParty
{
    // What happens when someone opens the closet.
    //   Opening   : the view locks on the bedroom while the finder pulls the door (the clock keeps running).
    //   Shout     : the door is open and the finder cries out.
    //   FadeOut   : the room goes black.
    //   Comic     : four panels are printed one by one, background first, then the figures on top.
    //   Collected : a card in the middle names the ending and how many of the four are found.
    // Closing the card starts the next night, or the true ending once all four are found.
    public sealed partial class PartySimulationManager
    {
        enum EndStage { None, Opening, Shout, FadeOut, Comic, Collected }

        const float ShoutHold = 3.4f, EndFade = 1.1f, PanelPrint = .7f, FigureAt = .85f, CardAfter = 1.3f;
        // When each panel starts, and when the page is complete.
        static readonly float[] PanelAt = { .3f, 3.5f, 6.7f, 10.1f };
        const float LastFrame = .32f, ComicEnd = 10.1f + FigureAt + 9 * LastFrame;

        EndStage endStage;
        float endT;
        Guest endFinder;
        bool phoneRang;
        Texture2D[] comicBack, reporter, phone, arrest, fading;
        Texture2D backGhost;
        GUIStyle endTitle, endName, endCount;

        // During the door pull the party clock runs at normal speed under the letterbox.
        bool EndingClockRuns => cine == Cine.Ending && endStage == EndStage.Opening;

        static Texture2D[] ComicFrames(string prefix, int count)
        {
            var frames = new Texture2D[count];
            for (int i = 0; i < count; i++) frames[i] = Resources.Load<Texture2D>("Party/Ending/" + prefix + (i + 1));
            return frames;
        }

        void LoadComic()
        {
            if (comicBack != null) return;
            comicBack = new[]
            {
                Resources.Load<Texture2D>("Party/Ending/p1_bg"), Resources.Load<Texture2D>("Party/Ending/p2_bg"),
                Resources.Load<Texture2D>("Party/Ending/p3_bg")
            };
            reporter = ComicFrames("p1_a", 4);
            phone = ComicFrames("p2_a", 6);
            arrest = ComicFrames("p3_a", 6);
            fading = ComicFrames("p4_", 9);
            backGhost = Resources.Load<Texture2D>("Party/Ending/p3_ghost");
        }

        // Called every frame before the other cinematics.
        void WatchEnding()
        {
            if (State == null) return;
            if (cine == Cine.None && endStage == EndStage.None)
            {
                if (State.Ended) { BeginEnding(Finder(), EndStage.Shout); return; }
                foreach (var route in SearchOrder)
                    if (Opening(this[route.Finder])) { BeginEnding(route.Finder, EndStage.Opening); return; }
                return;
            }
            if (cine != Cine.Ending) return;
            var kb = Keyboard.current;
            bool press = kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame ||
                                        kb.numpadEnterKey.wasPressedThisFrame);
            endT += Time.unscaledDeltaTime;
            switch (endStage)
            {
                case EndStage.Opening:
                    if (State.Ended) Enter(EndStage.Shout);
                    // Dylan came back, or midnight struck first.
                    else if (!Opening(this[endFinder])) CancelEnding();
                    break;
                case EndStage.Shout:
                    if (endT >= ShoutHold || (press && endT > .6f)) Enter(EndStage.FadeOut);
                    break;
                case EndStage.FadeOut:
                    Shade(Mathf.Clamp01(endT / EndFade));
                    if (endT < EndFade) break;
                    FindAnyObjectByType<UI.SpeechBubbleController>()?.HideAll();
                    if (sound) sound.Stop();
                    LoadComic();
                    phoneRang = false;
                    Enter(EndStage.Comic);
                    break;
                case EndStage.Comic:
                    if (!phoneRang && endT >= PanelAt[1] + FigureAt)
                    {
                        phoneRang = true;
                        Sfx("phone_vibrate_ring", volume: .7f);
                    }
                    // A key press prints the rest of the page at once.
                    if (press && endT < ComicEnd) endT = ComicEnd;
                    else if (endT >= ComicEnd + CardAfter || (press && endT > ComicEnd + .25f))
                    {
                        Sfx("ui_click");
                        Enter(EndStage.Collected);
                    }
                    break;
                case EndStage.Collected:
                    if (press && endT > .4f) FinishEnding();
                    break;
            }
        }

        Guest Finder()
        {
            foreach (var route in SearchOrder)
                if (route.Ending == State.Ending) return route.Finder;
            return endFinder;
        }

        void Enter(EndStage stage)
        {
            endStage = stage;
            endT = 0;
            if (stage == EndStage.Shout) endFinder = Finder();
        }

        void BeginEnding(Guest finder, EndStage stage)
        {
            cine = Cine.Ending;
            endFinder = finder;
            // Nothing may hold the clock while the door is being pulled.
            CloseMenu();
            paused = held = false;
            notebook = boardOpen = statusOpen = false;
            popup = 0;
            effects?.Hide();
            // The view goes to the middle of the bedroom wherever the ghost was.
            ghost?.ResetToStart();
            lastFloor = Floor;
            Enter(stage);
        }

        void CancelEnding()
        {
            if (cine == Cine.Ending) cine = Cine.None;
            endStage = EndStage.None;
            Shade(0);
        }

        // Restart calls this through ResetControls, so a new night never inherits the sequence.
        void ResetEnding()
        {
            if (cine == Cine.Ending || endStage != EndStage.None) CancelEnding();
        }

        void FinishEnding()
        {
            Sfx("ui_click");
            if (PartyProgress.TrueEndingUnlocked && !PartyProgress.TrueEndingSeen)
            {
                endStage = EndStage.None;
                // Stay on black and go straight into the epilogue.
                StartTrueEnding(true);
                return;
            }
            CancelEnding();
            Restart();
        }

        static int FoundCount()
        {
            int found = 0;
            foreach (var id in new[] { EndingId.E1, EndingId.E2, EndingId.E3, EndingId.E4 })
                if (PartyProgress.IsDiscovered(id)) found++;
            return found;
        }

        // ---------------------------------------------------------------- drawing
        // The page is laid out on a 3840 x 2160 sheet and drawn at a quarter of that on the 960 x 540 canvas.
        static Rect Sheet(float x, float y, float width, float height, float ox, float oy) =>
            new Rect(ox + x / 4, oy + y / 4, width / 4, height / 4);

        // Printed from the top edge down, like a sheet coming out of a printer.
        static void Print(Texture2D art, Rect r, float amount)
        {
            if (!art || amount <= 0) return;
            amount = Mathf.Clamp01(amount);
            GUI.BeginGroup(new Rect(r.x, r.y, r.width, r.height * amount));
            GUI.DrawTexture(new Rect(0, 0, r.width, r.height), art, ScaleMode.StretchToFill, true);
            GUI.EndGroup();
        }

        // A figure pops in: a quick fade with a small overshoot in size.
        static void Figure(Texture2D art, Rect r, float since)
        {
            if (!art || since <= 0) return;
            float t = Mathf.Clamp01(since / .28f);
            float size = Mathf.LerpUnclamped(.86f, 1, EaseOutBack(t));
            var grown = new Rect(r.center.x - r.width * size / 2, r.center.y - r.height * size / 2, r.width * size, r.height * size);
            var before = GUI.color;
            GUI.color = new Color(1, 1, 1, t);
            GUI.DrawTexture(grown, art, ScaleMode.StretchToFill, true);
            GUI.color = before;
        }

        static Texture2D Cycle(Texture2D[] frames, float since, float fps) =>
            frames[Mathf.Max(0, (int)(since * fps)) % frames.Length];

        void DrawEnding(float w, float h)
        {
            if (endStage is EndStage.Opening or EndStage.Shout or EndStage.FadeOut)
            {
                Fill(new Rect(0, 0, w, 43), Color.black);
                Fill(new Rect(0, h - 43, w, 43), Color.black);
                return;
            }
            Fill(new Rect(0, 0, w, h), Color.black);
            if (comicBack == null) return;
            float ox = (w - 960) / 2, oy = (h - 540) / 2;
            float t = endStage == EndStage.Collected ? ComicEnd + 10 : endT;

            // 1. The closet and the one who found it, phone in hand.
            float p = t - PanelAt[0];
            Print(comicBack[0], Sheet(82, 98, 2082, 944, ox, oy), p / PanelPrint);
            if (p > FigureAt)
            {
                var frame = Cycle(reporter, p - FigureAt, 5);
                Figure(frame, Sheet(232, 4, frame.width * 2, frame.height * 2, ox, oy), p - FigureAt);
            }
            // 2. The police desk and the ringing phone.
            p = t - PanelAt[1];
            Print(comicBack[1], Sheet(1749, 98, 1975, 944, ox, oy), p / PanelPrint);
            if (p > FigureAt) Figure(Cycle(phone, p - FigureAt, 6), Sheet(1920, 292, 1448, 724, ox, oy), p - FigureAt);
            // 3. Outside the house: the ghost watches from behind as he is led away.
            p = t - PanelAt[2];
            Print(comicBack[2], Sheet(82, 1104, 2212, 920, ox, oy), p / PanelPrint);
            if (p > FigureAt)
            {
                Figure(backGhost, Sheet(844, 1118, 197, 157, ox, oy), p - FigureAt - .5f);
                Figure(Cycle(arrest, p - FigureAt, 7), Sheet(408, 964, 1186, 1186, ox, oy), p - FigureAt);
            }
            // 4. The ghost fades. These nine pictures already hold their own background.
            p = t - PanelAt[3];
            if (p > 0)
            {
                var box = Sheet(2356, 1104, 1368, 920, ox, oy);
                if (p < FigureAt) Print(fading[0], box, p / PanelPrint);
                else GUI.DrawTexture(box, fading[Mathf.Min(8, (int)((p - FigureAt) / LastFrame))], ScaleMode.StretchToFill, true);
            }

            small.normal.textColor = new Color(1, 1, 1, .45f);
            if (endStage == EndStage.Comic)
                GUI.Label(new Rect(w - 170, h - 26, 160, 22), t < ComicEnd ? "Space  넘기기" : "Space  계속", small);
            small.normal.textColor = Paper;
            if (endStage != EndStage.Collected) return;

            // The card in the middle of the finished page.
            CardStyles();
            endTitle ??= new GUIStyle(label) { font = RoundFont, fontSize = 15, wordWrap = false, alignment = TextAnchor.MiddleCenter };
            endName ??= new GUIStyle(label) { font = RoundFont, fontSize = 27, wordWrap = false, alignment = TextAnchor.MiddleCenter };
            endCount ??= new GUIStyle(label) { font = RoundFont, fontSize = 16, wordWrap = false, alignment = TextAnchor.MiddleCenter };
            float show = Mathf.Clamp01(endT / .25f);
            Fill(new Rect(0, 0, w, h), new Color(0, 0, 0, .55f * show));
            float grow = Mathf.LerpUnclamped(.9f, 1, EaseOutBack(show));
            var card = new Rect(w / 2 - 190 * grow, h / 2 - 112 * grow, 380 * grow, 224 * grow);
            Panel(card);
            if (show < 1) return;
            endTitle.normal.textColor = Peach;
            GUI.Label(new Rect(card.x, card.y + 18, card.width, 24), "수집한 엔딩", endTitle);
            endName.normal.textColor = Gold;
            GUI.Label(new Rect(card.x, card.y + 46, card.width, 40), $"<{PartyState.NameOf((PongPlayer)endFinder)}의 발견>", endName);
            int found = FoundCount();
            for (int i = 0; i < 4; i++)
            {
                var dot = new Rect(card.center.x - 46 + i * 25, card.y + 98, 17, 17);
                Round(Grow(dot, 2), Ink, 11);
                Round(dot, i < found ? Amber : new Color(0, 0, 0, .45f), 9);
            }
            endCount.normal.textColor = Paper;
            GUI.Label(new Rect(card.x, card.y + 122, card.width, 24), $"{found}/4 수집 완료", endCount);
            bool last = PartyProgress.TrueEndingUnlocked && !PartyProgress.TrueEndingSeen;
            if (Chunky(new Rect(card.center.x - 95, card.y + 164, 190, 40), last ? "마지막 이야기" : "다음 회차", true)) FinishEnding();
        }
    }
}

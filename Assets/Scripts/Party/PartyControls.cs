using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static HouseParty.Guest;
using static HouseParty.PartyState;

namespace HouseParty
{
    public sealed partial class PartySimulationManager
    {
        PlayerFloorSwitcher ghost;
        Transform[] anchors;
        bool notebook, boardOpen;
        int selected, boardFirst, hintLevel, lastFloor, popup, popupFrame;
        SpriteRenderer punchBowl;
        Sprite plainPunch, spikedPunch;
        GUIStyle cardTitle, cardText, cardButton;
        float shakeTime, noticeUntil;
        string notice;
        Vector2 scroll;
        [SerializeField] Font observationFont;
        GUIStyle label, button, actionLabel;
        AudioClip rattle;
        AudioSource sound;
        SpriteRenderer neon, neonSwitch, speaker, ballView, phoneView;
        [SerializeField] Sprite neonOffSprite, neonOnSprite, neonSwitchOffSprite, neonSwitchOnSprite;
        int ballOrder, phoneOrder;
        Quaternion fanRest;
        Color speakerColor;
        readonly List<int> nearby = new();
        Vector2? tabOrigin;
        internal bool GhostOverTarget { get; private set; }
        PartyEffects effects;
        int Floor => ghost == null ? 1 : ghost.CurrentFloor;
        public bool CanUseWorld => State != null && !State.Ended && !Paused && !notebook && !boardOpen;

        void InitializeControls()
        {
            ghost = FindAnyObjectByType<PlayerFloorSwitcher>();
            foreach (var row in SearchOrder)
                if (PartyProgress.IsDiscovered(row.Ending)) Discoveries.Add(row.Ending);
            Ending += () => PartyProgress.Record(State.Ending);
            gameObject.AddComponent<UpstairsRecord>();
            var objects = PartyActions.Data.Objects;
            anchors = new Transform[int.Parse(objects[^1].Id.Substring(1)) + 1];
            foreach (var row in objects)
            {
                int id = int.Parse(row.Id.Substring(1));
                anchors[id] = map.InteractionAnchor(row.Anchor);
                if (!anchors[id]) throw new MissingReferenceException($"{row.Id} — {row.Anchor}");
            }
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            rattle = CreateRattle();
            neon = map.InteractionAnchor(objects[4].TargetAnchor).GetComponent<SpriteRenderer>();
            neonSwitch = anchors[5].GetComponent<SpriteRenderer>();
            speaker = map.Speaker.GetComponent<SpriteRenderer>();
            speakerColor = speaker.color;
            ballView = map.PingPongBall.GetComponent<SpriteRenderer>();
            ballOrder = ballView.sortingOrder;
            phoneView = map.Phone.GetComponent<SpriteRenderer>();
            phoneOrder = phoneView.sortingOrder;
            if (map.FanWings) fanRest = map.FanWings.localRotation;
            // O12 is the bowl itself, set on the empty counter so it can be outlined and swapped for
            // the spiked punch. The scene's PunchBowl is only an invisible marker.
            CreatePunchBowl();
            effects = new PartyEffects(transform);
            InitRoomProps();
            // These objects get their places from props created at run time.
            if (map.CupSpot) anchors[20] = anchors[21] = map.CupSpot;
            if (map.Tv) anchors[23] = map.Tv;
        }

        // The bowl is a separate 244 x 218 picture whose top-left corner sits at (361, 66) on the
        // 964 x 494 counter picture, which no longer has a bowl painted on it.
        void CreatePunchBowl()
        {
            if (!map.PunchCounter.TryGetComponent<SpriteRenderer>(out var counter) || !counter.sprite) return;
            var plain = Resources.Load<Texture2D>("Party/PunchBowl");
            var spiked = Resources.Load<Texture2D>("Party/PunchBowlSpiked");
            if (!plain) return;
            var table = counter.sprite;
            // The counter texture may be imported smaller than the source picture.
            float shrink = table.rect.width / 964f, unit = table.pixelsPerUnit / shrink;
            Sprite Art(Texture2D art)
            {
                art.filterMode = FilterMode.Point;
                return Sprite.Create(art, new Rect(0, 0, art.width, art.height), new Vector2(.5f, .5f), art.width / (244f / unit));
            }
            plainPunch = Art(plain);
            if (spiked) spikedPunch = Art(spiked);
            var bowl = new GameObject("Punch bowl");
            bowl.transform.SetParent(map.PunchCounter, false);
            // Bowl centre in source pixels from the picture's bottom-left corner, then relative to the pivot.
            float x = (361 + 122) * shrink - table.pivot.x, y = (494 - (66 + 109)) * shrink - table.pivot.y;
            bowl.transform.localPosition = new Vector3(x / table.pixelsPerUnit * (counter.flipX ? -1 : 1), y / table.pixelsPerUnit, 0);
            punchBowl = bowl.AddComponent<SpriteRenderer>();
            punchBowl.sharedMaterial = counter.sharedMaterial;
            punchBowl.sortingLayerID = counter.sortingLayerID;
            punchBowl.sortingOrder = counter.sortingOrder + 1;
            punchBowl.flipX = counter.flipX;
            punchBowl.sprite = plainPunch;
            anchors[12] = bowl.transform;
        }

        static AudioClip CreateRattle()
        {
            const int rate = 22050;
            var samples = new float[rate / 3];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                float hit = t < .13f ? t : t - .13f;
                samples[i] = .17f * Mathf.Exp(-hit * 35) *
                    (Mathf.Sin(820 * hit) + .5f * Mathf.Sin(2470 * hit) + .35f * Mathf.Sin(5930 * hit));
            }
            var clip = AudioClip.Create("O10", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void OnDestroy()
        {
            if (muted) AudioListener.volume = savedVolume;
            effects?.Dispose();
            DisposeRoomProps();
            if (punchBowl) Destroy(punchBowl.gameObject);
            if (plainPunch) Destroy(plainPunch);
            if (spikedPunch) Destroy(spikedPunch);
            if (rattle != null) Destroy(rattle);
            if (sound != null) Destroy(sound);
        }

        void OnDisable() => effects?.Hide();

        void ResetControls()
        {
            CloseMenu();
            statusOpen = false;
            ghost?.ResetToStart();
            effects?.Hide();
            nearby.Clear();
            lastFloor = Floor;
            selected = 0;
            tabOrigin = null;
            GhostOverTarget = false;
            boardFirst = -1;
            notebook = boardOpen = false;
            popup = 0;
            shakeTime = -1;
            noticeUntil = 0;
            if (map.FanWings) map.FanWings.localRotation = fanRest;
        }

        void Notice(string text)
        {
            notice = text;
            noticeUntil = Time.time + 3;
        }

        void UpdateProps()
        {
            // Two short rattles, each the length of the knock sound.
            float t = Time.time - shakeTime;
            bool rattling = t >= 0 && t < ShakeLength || t >= ShakeGap && t < ShakeGap + ShakeLength;
            map.Closet_2F.position = closetOrigin + Vector3.right * (rattling ? Mathf.Sin(t * 74) * .045f : 0);
            if (shakeAgain && t >= ShakeGap)
            {
                shakeAgain = false;
                Sfx("wardrobe_shake", 2);
            }
            // Dylan pockets the phone and takes it outside with him.
            bool taken = State.PhoneUsed && this[Dylan].ActionId != "D30";
            phoneView.sortingOrder = phoneOrder;
            if (map.Phone.gameObject.activeSelf == taken) map.Phone.gameObject.SetActive(!taken);
            map.Phone.position = phoneOrigin + Vector3.right * (State.Active(Signal.PhoneBuzz) ? Mathf.Sin(Time.time * 55) * .04f : 0);
            if (map.FanWings)
            {
                if (!State.Wind) map.FanWings.localRotation = fanRest;
                else if (!Paused && !State.Ended) map.FanWings.Rotate(0, 0, 380f * Time.deltaTime);
            }
            ballView.sortingOrder = State.Ball is BallState.Carried or BallState.Placing ? 2 : ballOrder;
            // Cloudy only while the strong drink is waiting in the bowl. Clear again once Jamie has drunk it.
            if (punchBowl) punchBowl.sprite = State.StrongPunch && spikedPunch ? spikedPunch : plainPunch;
            bool lit = State.Active(Signal.NeonOn);
            neon.sprite = lit ? neonOnSprite : neonOffSprite;
            neonSwitch.sprite = lit ? neonSwitchOnSprite : neonSwitchOffSprite;
            speaker.color = State.SpeakerOff ? speakerColor * new Color(.55f, .55f, .55f) : speakerColor;
            UpdateRoomProps();
        }

        // Every object can be looked at. The card decides whether its button is live.
        bool Available(int id) => id is not (3 or 15 or 21 or 22);

        bool CanAct(int id) => id switch
        {
            2 => CanSkip, 4 => CanStrengthen, 5 => CanNeon, 6 => true, 7 => CanRoll, 8 => CanBuzz,
            9 => !State.Ended, 10 => CanShake, 20 => CanSpill, 23 => CanGlitch, _ => false
        };

        void Act(int id)
        {
            ghost.GetComponent<PlayerMove>()?.Interact(id, anchors[id].position);
            switch (id)
            {
                case 2: SkipSong(); break;
                case 4:
                    StrengthenPunch();
                    Notice("술병이 펀치볼로 쏟아졌다. 다음 정각 칵테일이 독해진다.");
                    break;
                case 5:
                    SetNeon(true);
                    Notice(Now < PhotoTime ? "네온사인이 켜졌다. 제스가 스위치를 확인하러 온다." : "네온사인이 켜졌다. 단체 사진을 찍을 시간이다.");
                    break;
                case 6: boardOpen = true; boardFirst = -1; break;
                case 7: RollBall(); break;
                case 8: BuzzPhone(); break;
                case 9: SetRecordPlaying(!State.Record); break;
                case 10: ShakeCloset(); break;
                case 20: SpillCup(); break;
                case 23: GlitchTv(); break;
            }
        }

        // One line of live state above the description.
        string StatusOf(int id) => id switch
        {
            1 => FanStatus,
            2 => State.SpeakerOff ? "꺼져 있다" : State.Active(Signal.FastSong) ? "신나는 곡이 나오는 중" : $"남은 신나는 곡 {State.FastSongsLeft}",
            4 => State.BottleUsed ? "빈 병이 쓰러져 있다" : "아직 서 있다",
            5 => State.Active(Signal.NeonOn) ? "켜져 있다" : Now < State.PhotoAt ? $"다음 사진까지 {State.PhotoAt - Now}분" : Now < PhotoTime ? "꺼짐, 아직 열한 시 전" : "꺼짐",
            6 or 7 => State.Schedule,
            8 => State.Active(Signal.PhoneBuzz) ? "울리는 중" : "조용하다",
            9 => (State.Record ? "재생 중" : "멈춤") + (State.SpeakerOff ? ", 아래층이 조용하다" : ", 아래층 음악에 묻힌다"),
            10 => State.Listening ? $"제스가 귀 기울이는 중, {State.ListenUntil - Now}분" : "방에 듣는 사람이 없다",
            11 => HoodieStatus,
            12 => PunchStatus,
            17 => State.Ball == BallState.UnderFridge ? "밑에 탁구공이 보인다" : "밑은 비어 있다",
            18 => WindowStatus,
            19 => "담요, " + BlanketStatus,
            20 => (State.CupSpilt ? "쏟아져 있다" : "가득 차 있다") + ", 헤드폰은 " + HeadphoneStatus,
            23 => TvStatus,
            _ => ""
        };

        // Space, Tab, the prompt and the outline all use this same set of valid targets.
        void RefreshTargets()
        {
            nearby.Clear();
            var hoodieView = ActiveHoodieView;
            anchors[11] = hoodieView ? hoodieView.transform : map.Sofa;
            anchors[13] = Floor == 1 ? map.Stairs_1F : map.Stairs_2F;
            Vector2 pos = ghost ? ghost.InteractionCenter : Vector2.zero;
            int closest = 0;
            float bestDistance = float.PositiveInfinity;
            if (ghost && !State.Ended && !Paused)
            {
                for (int id = 1; id < anchors.Length; id++)
                {
                    if (!anchors[id] || !anchors[id].gameObject.activeInHierarchy || !Available(id)) continue;
                    var row = PartyActions.Data.ObjectFor(id);
                    if (row == null || id != 13 && row.Floor != Floor) continue;
                    float distance = Vector2.Distance(pos, anchors[id].position);
                    // The ball sits above its approach point on the near edge of the table.
                    if (id == 7) distance = Mathf.Min(distance, Vector2.Distance(pos, map.PingPongBall.position));
                    float reach = id == 18 ? 2.05f : 1.65f;
                    if (id == 13 ? !ghost.InStairRange : distance > reach) continue;

                    // Keep Tab order stable while scoring automatic focus by distance.
                    nearby.Add(id);
                    if (distance < bestDistance || (distance == bestDistance && id == selected))
                    {
                        closest = id;
                        bestDistance = distance;
                    }
                }
            }
            GhostOverTarget = bestDistance < .75f;
            if (!nearby.Contains(6)) boardOpen = false;
            // A small amount of movement after releasing the keys is normal.
            if (tabOrigin.HasValue && nearby.Contains(selected) && Vector2.Distance(pos, tabOrigin.Value) < .35f) return;
            tabOrigin = null;
            selected = closest;
        }

        void LateUpdate()
        {
            if (State == null || effects == null) return;
            // A tick, a pickup or a floor change can invalidate a choice after input.
            RefreshTargets();
            effects.BeginFrame();
            if (CanUseWorld)
            {
                foreach (int id in nearby)
                {
                    bool focus = id == selected;
                    var visual = id switch { 7 => map.PingPongBall, _ => anchors[id] };
                    effects.Outline(visual.GetComponent<SpriteRenderer>(), focus, id == 13 && Floor == 1);
                }
            }
            if (Floor == 1 && State.Wind && !State.Ended)
            {
                var noah = this[Noah];
                effects.Wind(map.FanWings ? map.FanWings.position : map.Fan.position,
                    NearSofa && noah.Floor == 1 ? noah.Position + new Vector2(0, .54f * (characterScale - 1f)) :
                    (Vector2)map.Sofa.position, Paused ? 0 : Time.deltaTime);
            }
            effects.EndFrame();
        }

        void HandleControls()
        {
            var kb = Keyboard.current;
            if (kb == null || ghost == null || loadingTitle || InCinematic) return;
            if (popup != 0)
            {
                // The clock is held while the card is open. Space or Enter presses its button.
                if (State.Ended || kb.escapeKey.wasPressedThisFrame)
                {
                    popup = 0;
                    Sfx("ui_back");
                }
                else if (Time.frameCount != popupFrame &&
                         (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) PressCard();
                return;
            }
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (confirmTitle) confirmTitle = false;
                else if (menuOpen) CloseMenu();
                else if (boardOpen || notebook || statusOpen) boardOpen = notebook = statusOpen = false;
                else OpenMenu();
                return;
            }
            if (menuOpen) return;
            if (kb.hKey.wasPressedThisFrame) ToggleNotebook();
            if (State.Ended)
            {
                if (kb.enterKey.wasPressedThisFrame) Restart();
                return;
            }
            if (Paused) return;
            bool changed = Floor != lastFloor;
            lastFloor = Floor;
            if (changed) Sfx(Floor == 2 ? "stairs_up" : "stairs_down");
            if (changed && Floor == 1 && !State.Visited)
            {
                if (BeginDescent()) return;
                FirstVisit();
            }
            RefreshTargets();
            if (!CanUseWorld || changed || selected == 0) return;
            if (nearby.Count > 1 && kb.tabKey.wasPressedThisFrame)
            {
                selected = nearby[(nearby.IndexOf(selected) + 1) % nearby.Count];
                tabOrigin = ghost.InteractionCenter;
            }
            if (selected == 13)
            {
                ghost.HandleStairInput();
                return;
            }
            if (!kb.spaceKey.wasPressedThisFrame) return;
            popup = selected;
            popupFrame = Time.frameCount;
            Sfx("ui_click");
        }

        void PressCard()
        {
            int id = popup;
            var row = PartyActions.Data.ObjectFor(id);
            popup = 0;
            if (row != null && !string.IsNullOrEmpty(row.Button) && CanAct(id))
            {
                Sfx("ui_confirm");
                Act(id);
            }
            else Sfx("ui_back");
        }

        string Prompt => selected == 13 ? (Floor == 1 ? "2층으로 올라가기" : "1층으로 내려가기")
            : PartyActions.Data.ObjectFor(selected)?.Title ?? "";

        void DrawAction(Vector3 point, float w, float h)
        {
            actionLabel ??= new GUIStyle(label) { fontSize = 14, fontStyle = FontStyle.Normal, wordWrap = false };
            string text = $"[{Prompt}]";
            float width = actionLabel.CalcSize(new GUIContent(text)).x + 10;
            float x = Mathf.Clamp(point.x - width / 2, 5, w - width - 5);
            float y = Mathf.Clamp(h - point.y - (selected == 18 ? 54 : 43), 43, h - 74);
            actionLabel.normal.textColor = new Color32(46, 24, 25, 255);
            for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
                if (i != 0 || j != 0) GUI.Label(new Rect(x + i, y + j, width, 26), text, actionLabel);
            actionLabel.normal.textColor = new Color32(255, 232, 68, 255);
            GUI.Label(new Rect(x, y, width, 26), text, actionLabel);
        }

        void OnGUI()
        {
            if (State == null) return;
            label ??= new GUIStyle(GUI.skin.label) { font = RoundFont, fontSize = 15, richText = true,
                alignment = TextAnchor.MiddleCenter, wordWrap = true };
            button ??= new GUIStyle(GUI.skin.button) { font = RoundFont, fontSize = 15 };
            var matrix = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 540f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float w = Screen.width / scale, h = Screen.height / scale;
            DrawHud(w, h);
            if (InCinematic)
            {
                DrawCinematic(w, h, scale);
                if (!loadingTitle) DrawClock(w);
                GUI.matrix = matrix;
                return;
            }
            if (!loadingTitle && !menuOpen && !notebook) DrawClock(w);
            var cam = Camera.main;
            if (cam && !notebook && !menuOpen) DrawBroadcast(cam, scale);
            if (cam && !notebook && !menuOpen) DrawGauges(cam, scale);
            if (CanUseWorld && selected != 0 && cam)
            {
                var target = selected == 7 ? map.PingPongBall : anchors[selected];
                Vector3 p = cam.WorldToScreenPoint(target.position) / scale;
                DrawAction(p, w, h);
            }
            if (notebook) DrawNotebook(w, h);
            else if (boardOpen) DrawBoard(w, h);
            else if (popup != 0) DrawCard(w, h);
            GUI.matrix = matrix;
        }

        // Object card: title, live state, the hint from the data table and one button.
        // An amber button acts. A grey one tells why the ghost cannot.
        void CardStyles()
        {
            cardTitle ??= new GUIStyle(label) { font = RoundFont, fontSize = 24, fontStyle = FontStyle.Normal, wordWrap = false, alignment = TextAnchor.MiddleLeft };
            cardText ??= new GUIStyle(label) { font = RoundFont, fontSize = 14, fontStyle = FontStyle.Normal, alignment = TextAnchor.UpperLeft };
            cardButton ??= new GUIStyle(label) { font = RoundFont, fontSize = 13, fontStyle = FontStyle.Normal, wordWrap = true, alignment = TextAnchor.UpperLeft };
        }

        void DrawCard(float w, float h)
        {
            var row = PartyActions.Data.ObjectFor(popup);
            if (row == null) { popup = 0; return; }
            CardStyles();
            bool hasAction = !string.IsNullOrEmpty(row.Button);
            bool live = hasAction && CanAct(popup);
            string action = !hasAction ? row.Disabled
                : !live ? (string.IsNullOrEmpty(row.Disabled) ? row.Button : row.Disabled)
                : popup == 9 && State.Record && !string.IsNullOrEmpty(row.AltButton) ? row.AltButton : row.Button;
            if (string.IsNullOrEmpty(action)) action = "내 힘으론 움직일 수 없을 것 같다.";

            Fill(new Rect(0, 43, w, h - 86), Backdrop);
            var box = new Rect(w / 2 - 160, h / 2 - 140, 320, 280);
            Panel(box);
            float x = box.x + 20, width = box.width - 40;
            cardTitle.normal.textColor = Gold;
            GUI.Label(new Rect(x, box.y + 14, width - 16, 32), row.Title, cardTitle);
            cardButton.normal.textColor = Peach;
            // The round font has no middle dot.
            GUI.Label(new Rect(x, box.y + 50, width, 36), StatusOf(popup), cardButton);
            cardText.normal.textColor = Paper;
            GUI.Label(new Rect(x, box.y + 90, width, 110), row.Info, cardText);
            if (Chunky(new Rect(x, box.yMax - 72, width, 36), action, live, live ? 17 : 13)) PressCard();
            small.normal.textColor = new Color32(190, 170, 186, 255);
            GUI.Label(new Rect(x, box.yMax - 26, width, 18), live ? "Space  실행     Esc  닫기" : "Esc  닫기", small);
            small.normal.textColor = Paper;
            if (CloseButton(new Vector2(box.xMax - 8, box.y + 8))) popup = 0;
        }

        // Faint lines above the TV, one at a time, like a set left on in the next room.
        GUIStyle airText;
        void DrawBroadcast(Camera cam, float scale)
        {
            if (Floor != 1 || !map.Tv || !State.TvOn) return;
            var data = PartyActions.Data;
            var lines = State.TvStatic ? data.BroadcastStatic : data.Broadcast;
            if (lines == null || lines.Length == 0) return;
            // A new line every 2.5 game minutes (five seconds), fading in and out. Static flickers faster.
            float period = State.TvStatic ? .6f : 2.5f;
            double clock = TimeInMinutes / period;
            int index = (int)(clock % lines.Length);
            float phase = (float)(clock - System.Math.Floor(clock));
            float fade = Mathf.Clamp01(Mathf.Min(phase, 1 - phase) * 5);
            if (State.TvStatic) fade = .55f + .45f * Mathf.Sin(Time.unscaledTime * 31);
            airText ??= new GUIStyle(label) { font = RoundFont, fontSize = 12, wordWrap = true, alignment = TextAnchor.LowerCenter };
            Vector3 p = cam.WorldToScreenPoint(map.Tv.position + new Vector3(0, .95f, 0)) / scale;
            var rect = new Rect(p.x - 130, Screen.height / scale - p.y - 44, 260, 44);
            // Two soft offset copies under the text make it look out of focus.
            airText.normal.textColor = new Color(.05f, .1f, .08f, .30f * fade);
            GUI.Label(new Rect(rect.x - 1.5f, rect.y + 1, rect.width, rect.height), lines[index], airText);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1, rect.width, rect.height), lines[index], airText);
            airText.normal.textColor = State.TvStatic ? new Color(.85f, .9f, 1f, .62f * fade) : new Color(.78f, 1f, .86f, .58f * fade);
            GUI.Label(rect, lines[index], airText);
        }

        // Gauges ride above the three guests whose state the chains pass through.
        GUIStyle gaugeLabel;
        void DrawGauges(Camera cam, float scale)
        {
            gaugeLabel ??= new GUIStyle(label) { fontSize = 11, fontStyle = FontStyle.Normal, wordWrap = false };
            Gauge(cam, scale, Jamie, "취기", State.Drunkenness, Rules.SleepAt, new Color32(255, 150, 190, 255));
            Gauge(cam, scale, Max, "열기", State.Heat, Rules.HeatMax, new Color32(255, 170, 70, 255));
            if (!State.HasBlanket) Gauge(cam, scale, Noah, "추위", State.Cold, Rules.ColdMax, new Color32(140, 215, 255, 255));
        }

        void Gauge(Camera cam, float scale, Guest who, string title, int value, int max, Color color)
        {
            var npc = this[who];
            if (npc.Floor != Floor || value <= 0 || map.Outside(npc)) return;
            Vector3 p = cam.WorldToScreenPoint(npc.transform.position + new Vector3(0, .95f * characterScale, 0)) / scale;
            float width = 34 + max * 10;
            var pill = new Rect(p.x - width / 2, Screen.height / scale - p.y - 9, width, 16);
            Round(Grow(pill, 2), Ink, 10);
            Round(pill, Plum, 8);
            gaugeLabel.font = RoundFont;
            gaugeLabel.fontStyle = FontStyle.Normal;
            gaugeLabel.normal.textColor = color;
            GUI.Label(new Rect(pill.x + 2, pill.y, 30, 16), title, gaugeLabel);
            for (int i = 0; i < max; i++)
                Round(new Rect(pill.x + 31 + i * 10, pill.y + 4, 8, 8), i < value ? color : new Color(0, 0, 0, .45f), 4);
        }

        // One row per match, in playing order.
        void DrawBoard(float w, float h)
        {
            CardStyles();
            Fill(new Rect(0, 43, w, h - 86), Backdrop);
            var box = new Rect(w / 2 - 160, h / 2 - 140, 320, 280);
            Panel(box);
            float x = box.x + 20, width = box.width - 40;
            cardTitle.normal.textColor = Gold;
            GUI.Label(new Rect(x, box.y + 14, width - 16, 32), "차례 칠판", cardTitle);
            cardButton.normal.textColor = Peach;
            GUI.Label(new Rect(x, box.y + 50, width, 36), State.Schedule + "\n바꿀 두 이름을 고르세요", cardButton);
            // Each row reads  name  VS  name.
            const float gap = 44;
            float side = (width - gap) / 2;
            cardTitle.fontSize = 17;
            cardTitle.alignment = TextAnchor.MiddleCenter;
            cardTitle.normal.textColor = Peach;
            for (int row = 0; row < 3; row++)
                GUI.Label(new Rect(x + side, box.y + 98 + row * 50, gap, 38), "VS", cardTitle);
            cardTitle.fontSize = 24;
            cardTitle.alignment = TextAnchor.MiddleLeft;
            for (int i = 0; i < 6; i++)
            {
                var r = new Rect(x + (i % 2) * (side + gap), box.y + 98 + (i / 2) * 50, side, 34);
                bool picked = boardFirst == i;
                bool pressed = Chunky(r, NameOf(State.Board[i]), !picked, 16);
                if (picked && GUI.Button(r, GUIContent.none, GUIStyle.none)) pressed = true;
                if (!pressed) continue;
                if (boardFirst < 0) boardFirst = i;
                else if (picked) boardFirst = -1;
                else { SwapBoard(boardFirst, i); boardFirst = -1; }
            }
            small.normal.textColor = new Color32(190, 170, 186, 255);
            GUI.Label(new Rect(x, box.yMax - 26, width, 18), "한 줄이 한 경기     Esc  닫기", small);
            small.normal.textColor = Paper;
            if (CloseButton(new Vector2(box.xMax - 8, box.y + 8))) boardOpen = false;
        }

        string ClueText()
        {
            var found = new List<string>();
            int flags = (int)(Clues | State.Forks);
            var forks = PartyActions.Data.Forks;
            for (int i = 0; i < forks.Length; i++)
                if ((flags & (1 << i)) != 0) found.Add(forks[i].Title);
            return found.Count == 0 ? "아직 없음" : string.Join(", ", found);
        }

        GUIStyle noteText;
        void DrawNotebook(float w, float h)
        {
            CardStyles();
            noteText ??= new GUIStyle(label) { fontSize = 12, alignment = TextAnchor.UpperLeft, normal = { textColor = Paper } };
            Fill(new Rect(0, 43, w, h - 86), Backdrop);
            var box = new Rect(w / 2 - 250, 62, 500, h - 124);
            Panel(box);
            float x = box.x + 22, width = box.width - 44, y = box.y + 14;
            cardTitle.normal.textColor = Gold;
            GUI.Label(new Rect(x, y, 200, 32), "기억 노트", cardTitle);
            // One chip per ending. Found ones light up.
            for (int i = 0; i < SearchOrder.Length; i++)
            {
                var ending = SearchOrder[i];
                bool found = Discoveries.Contains(ending.Ending);
                var chip = new Rect(box.xMax - 44 - (SearchOrder.Length - i) * 62, y + 6, 56, 22);
                Round(chip, found ? Amber : new Color(0, 0, 0, .35f), 11);
                chunkyText ??= new GUIStyle(label) { font = RoundFont, fontStyle = FontStyle.Normal, wordWrap = false };
                chunkyText.fontSize = 13;
                chunkyText.normal.textColor = found ? Ink : new Color32(170, 150, 166, 255);
                GUI.Label(chip, found ? ending.Name : "?", chunkyText);
            }
            y += 42;
            cardButton.normal.textColor = Peach;
            GUI.Label(new Rect(x, y, width, 18), $"취기 {State.Drunkenness}/{Rules.SleepAt}     열기 {State.Heat}/{Rules.HeatMax}     추위 {State.Cold}/{Rules.ColdMax}     얼룩 {(State.Stained ? "있음" : "없음")}", cardButton);
            y += 22;
            GUI.Label(new Rect(x, y, width, 62), $"후드집업  {HoodieStatus}\n창문  {WindowStatus}\n선풍기  {FanStatus}\n헤드폰  {HeadphoneStatus}", noteText);
            y += 66;
            cardButton.normal.textColor = Gold;
            GUI.Label(new Rect(x, y, width, 18), "본 갈림길", cardButton);
            GUI.Label(new Rect(x, y + 18, width, 34), ClueText(), noteText);
            y += 56;
            if (Chunky(new Rect(x, y, 120, 26), $"엔딩 힌트 {hintLevel + 1}/3", true, 13)) hintLevel = (hintLevel + 1) % 3;
            GUI.Label(new Rect(x + 132, y - 4, width - 132, 40), string.Join("\n", System.Array.ConvertAll(SearchOrder,
                e => e.Name + "  " + e.Hints[hintLevel])).Replace("\n맥스", "     맥스").Replace("\n노아", "     노아"), noteText);
            y += 44;
            cardButton.normal.textColor = Gold;
            GUI.Label(new Rect(x, y, width, 18), "오늘 밤의 일지", cardButton);
            y += 20;
            var log = new Rect(x, y, width, box.yMax - y - 16);
            Round(log, new Color(0, 0, 0, .28f), 10);
            GUILayout.BeginArea(new Rect(log.x + 8, log.y + 6, log.width - 12, log.height - 12));
            scroll = GUILayout.BeginScrollView(scroll);
            for (int i = Journal.Count - 1; i >= 0; i--) GUILayout.Label(Journal[i], noteText);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            if (CloseButton(new Vector2(box.xMax - 8, box.y + 8))) notebook = false;
        }
    }
}

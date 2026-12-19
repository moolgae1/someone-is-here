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
        int selected, boardFirst, hintLevel, lastFloor;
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
        PartyEffects effects;
        int Floor => ghost == null ? 1 : ghost.CurrentFloor;
        public bool CanUseWorld => State != null && !State.Ended && !Paused && !notebook && !boardOpen;

        void InitializeControls()
        {
            ghost = FindAnyObjectByType<PlayerFloorSwitcher>();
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
            effects = new PartyEffects(transform);
            InitRoomProps();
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
            boardFirst = -1;
            notebook = boardOpen = false;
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
            float t = Time.time - shakeTime;
            map.Closet_2F.position = closetOrigin + Vector3.right * (t < .32f ? Mathf.Sin(t * 74) * .045f : 0);
            var dylan = this[Dylan];
            bool carrying = dylan.ActionId == "D31" ||
                dylan.ActionId == "D32" && dylan.Until - Now > 2;
            phoneView.sortingOrder = carrying ? 1 : phoneOrder;
            if (State.PhoneUsed && dylan.ActionId != "D30")
                map.Phone.position = carrying ? dylan.transform.position + new Vector3(.34f, .13f, 0) : map.Nightstand.position + Vector3.up * .16f;
            else map.Phone.position = phoneOrigin + Vector3.right * (State.Active(Signal.PhoneBuzz) ? Mathf.Sin(Time.time * 55) * .04f : 0);
            if (map.FanWings)
            {
                if (!State.Wind) map.FanWings.localRotation = fanRest;
                else if (!Paused && !State.Ended) map.FanWings.Rotate(0, 0, 380f * Time.deltaTime);
            }
            ballView.sortingOrder = State.Ball is BallState.Carried or BallState.Placing ? 2 : ballOrder;
            bool lit = State.Active(Signal.NeonOn);
            neon.sprite = lit ? neonOnSprite : neonOffSprite;
            neonSwitch.sprite = lit ? neonSwitchOnSprite : neonSwitchOffSprite;
            speaker.color = State.SpeakerOff ? speakerColor * new Color(.55f, .55f, .55f) : speakerColor;
            UpdateRoomProps();
        }

        bool Available(int id) => id switch
        {
            2 => CanSkip, 3 => !State.SpeakerOff, 4 => CanStrengthen, 5 => CanNeon,
            7 => CanRoll, 8 => CanBuzz, 10 => CanShake, 14 or 15 => false, 19 => State.HasBlanket, _ => true
        };

        // Space, Tab, the prompt and the outline all use this same set of valid targets.
        void RefreshTargets()
        {
            nearby.Clear();
            var hoodieView = ActiveHoodieView;
            var blanketView = ActiveBlanketView;
            anchors[11] = hoodieView ? hoodieView.transform : map.Sofa;
            anchors[19] = blanketView ? blanketView.transform : map.Blanket;
            anchors[13] = Floor == 1 ? map.Stairs_1F : map.Stairs_2F;
            if (ghost && !State.Ended && !Paused)
            {
                if (ghost.InStairRange) nearby.Add(13); // PlayerFloorSwitcher owns Space here.
                else
                {
                    Vector2 pos = ghost.transform.position;
                    for (int id = 1; id < anchors.Length; id++)
                    {
                        if (id == 13 || !Available(id) || !anchors[id] ||
                            PartyActions.Data.ObjectFor(id).Floor != Floor || !anchors[id].gameObject.activeInHierarchy) continue;
                        // The sofa blocks the lower half of the window. Include the reach to its sill.
                        float reach = id == 18 ? 2.05f : 1.65f;
                        if (Vector2.Distance(pos, anchors[id].position) <= reach) nearby.Add(id);
                    }
                }
            }
            if (!nearby.Contains(6)) boardOpen = false;
            if (!nearby.Contains(selected)) selected = nearby.Count == 0 ? 0 : nearby[0];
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
                    // O02 and O03 share one physical speaker. The fan body includes the grille.
                    if (id == 3 && nearby.Contains(2)) continue;
                    bool focus = id == selected || (id == 2 && selected == 3);
                    var visual = id switch { 7 => map.PingPongBall, 12 => map.PunchCounter, _ => anchors[id] };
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
            if (kb == null || ghost == null) return;
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (menuOpen) CloseMenu();
                else if (boardOpen || notebook || statusOpen) boardOpen = notebook = statusOpen = false;
                else if (!State.Ended) OpenMenu();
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
            if (changed && Floor == 1 && !State.Visited)
            {
                State.Visited = true;
                if (CanBlockStairs) Pulse(Dylan, "D61");
            }
            lastFloor = Floor;
            RefreshTargets();
            if (!CanUseWorld || changed || selected == 0 || selected == 13) return;
            if (nearby.Count > 1 && kb.tabKey.wasPressedThisFrame)
                selected = nearby[(nearby.IndexOf(selected) + 1) % nearby.Count];
            if (!kb.spaceKey.wasPressedThisFrame) return;
            ghost.GetComponent<PlayerMove>()?.Interact(selected, anchors[selected].position);
            switch (selected)
            {
                case 1: SetColdWind(!State.Wind); break;
                case 2: SkipSong(); break;
                case 3: SetSpeakerOff(true); break;
                case 4: StrengthenPunch(); break;
                case 5:
                    SetNeon(true);
                    Notice(Now < PhotoTime ? "네온사인이 켜졌다. 제스가 스위치를 확인하러 온다." : "네온사인이 켜졌다. 단체 사진을 찍을 시간이다.");
                    break;
                case 6: boardOpen = true; boardFirst = -1; break;
                case 7: RollBall(); break;
                case 8: BuzzPhone(); break;
                case 9: SetRecordPlaying(!State.Record); break;
                case 10: ShakeCloset(); break;
                case 11: Notice("후드집업 · " + HoodieStatus); break;
                case 12: Notice("펀치 · " + PunchStatus); break;
                case 16: Notice("옷걸이 · " + HangerStatus); break;
                case 17: Notice(State.Ball == BallState.UnderFridge ? "냉장고 밑에 탁구공이 보인다." : "냉장고 아래 좁은 틈이 있다."); break;
                case 18: ToggleWindow(); break;
                case 19: Notice("담요 · " + BlanketStatus); break;
            }
        }

        string Prompt => selected switch
        {
            1 => State.Wind ? "선풍기 끄기" : "소파 쪽으로 선풍기 켜기",
            2 => "신나는 곡 틀기", 3 => "스피커 끄기", 4 => "술병 기울이기",
            5 => "네온사인 켜기", 6 => "대진 순서 바꾸기", 7 => "공 굴리기",
            8 => "휴대폰 울리기", 9 => State.Record ? "레코드 끄기" : "레코드 켜기",
            10 => "옷장 흔들기", 11 => "후드집업 살피기", 12 => "펀치 살피기",
            13 => Floor == 1 ? "2층으로 올라가기" : "1층으로 내려가기",
            16 => "옷걸이 살피기", 17 => "냉장고 밑 살피기",
            18 => State.WindowOpen ? "창문 닫기" : "창문 열기", 19 => "담요 살피기",
            _ => ""
        };

        void DrawAction(Vector3 point, float w, float h)
        {
            actionLabel ??= new GUIStyle(label) { fontSize = 14, fontStyle = FontStyle.Bold, wordWrap = false };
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
            label ??= new GUIStyle(GUI.skin.label) { font = observationFont, fontSize = 15, richText = true,
                alignment = TextAnchor.MiddleCenter, wordWrap = true };
            button ??= new GUIStyle(GUI.skin.button) { font = observationFont, fontSize = 15 };
            var matrix = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 540f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float w = Screen.width / scale, h = Screen.height / scale;
            DrawHud(w, h);
            var cam = Camera.main;
            if (CanUseWorld && selected != 0 && cam)
            {
                Vector3 p = cam.WorldToScreenPoint(anchors[selected].position) / scale;
                DrawAction(p, w, h);
            }
            if (notebook) DrawNotebook(w, h);
            else if (boardOpen) DrawBoard(w, h);
            GUI.matrix = matrix;
        }

        void DrawBoard(float w, float h)
        {
            GUILayout.BeginArea(new Rect(w / 2 - 310, h / 2 - 70, 620, 140), GUI.skin.window);
            GUILayout.Label("차례 칠판   ·   " + State.Schedule + "     두 자리를 선택하세요    Esc 닫기", label);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 6; i++)
            {
                if (GUILayout.Button((boardFirst == i ? "✓ " : "") + NameOf(State.Board[i]), button, GUILayout.Height(42)))
                {
                    if (boardFirst < 0) boardFirst = i;
                    else { SwapBoard(boardFirst, i); boardFirst = -1; }
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        string ClueText()
        {
            var found = new List<string>();
            int flags = (int)(Clues | State.Forks);
            var forks = PartyActions.Data.Forks;
            for (int i = 0; i < forks.Length; i++)
                if ((flags & (1 << i)) != 0) found.Add(forks[i].Title);
            return found.Count == 0 ? "아직 없음" : string.Join(" · ", found);
        }

        void DrawNotebook(float w, float h)
        {
            GUILayout.BeginArea(new Rect(w / 2 - 360, 66, 720, h - 115), GUI.skin.window);
            GUILayout.Label($"기억 노트    발견 기록 {string.Join(", ", Discoveries)}", label);
            GUILayout.Label("단서  " + ClueText(), label);
            GUILayout.Label($"취기 {State.Drunkenness}  얼룩 {(State.Stained ? "있음" : "없음")}  후드집업 {HoodieStatus}  선풍기 {State.ColdMinutes}분  창문 {(State.WindowOpen ? "열림" : "닫힘")}\n담요 {BlanketStatus}  옷걸이 {HangerStatus}  ·  {State.Schedule}", label);
            if (GUILayout.Button($"엔딩 힌트   {hintLevel + 1} / 3", button)) hintLevel = (hintLevel + 1) % 3;
            GUILayout.Label(string.Join("    ", System.Array.ConvertAll(SearchOrder,
                e => e.Name + " · " + e.Hints[hintLevel])), label);
            scroll = GUILayout.BeginScrollView(scroll);
            for (int i = Journal.Count - 1; i >= 0; i--) GUILayout.Label(Journal[i], label);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}

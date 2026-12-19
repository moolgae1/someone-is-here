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
        [Header("Prop Visuals")]
        [SerializeField] Sprite neonOffSprite;
        [SerializeField] Sprite neonOnSprite;
        [SerializeField] Sprite neonSwitchOffSprite;
        [SerializeField] Sprite neonSwitchOnSprite;
        GUIStyle label, button;
        AudioClip rattle;
        AudioSource sound;
        Transform wings;
        SpriteRenderer fan, neon, neonSwitch, speaker, door, livingRoom;
        Color neonColor, speakerColor, doorColor;
        readonly List<int> nearby = new();
        int Floor => ghost == null ? 1 : ghost.CurrentFloor;

        void InitializeControls()
        {
            ghost = FindAnyObjectByType<PlayerFloorSwitcher>();
            livingRoom = GameObject.Find("bg_livingroom_0")?.GetComponent<SpriteRenderer>();
            anchors = new[] { null, map.Fan, map.Speaker, map.Speaker, map.PunchCounter,
                map.NeonSwitch, map.Chalkboard, map.PingPongBall, map.Phone, map.RecordDrawer_2F,
                map.Closet_2F, map.Hoodie, map.KitchenCounter, map.Stairs_1F, map.BackDoor };
            fan = map.Fan != null ? map.Fan.GetComponent<SpriteRenderer>() : null;
            // Some scenes use a multipart fan while the original serialized anchor remains.
            if (fan == null || fan.sprite == null)
            {
                foreach (var part in FindObjectsByType<SpriteRenderer>())
                {
                    if (part.name.StartsWith("fan_body")) anchors[1] = part.transform;
                    if (part.name.StartsWith("fan_wings")) wings = part.transform;
                }
            }
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            rattle = CreateRattle();
            if (map.NeonSign != null && map.NeonSign.TryGetComponent(out neon)) neonColor = neon.color;
            if (map.NeonSwitch != null) map.NeonSwitch.TryGetComponent(out neonSwitch);
            if (map.Speaker != null && map.Speaker.TryGetComponent(out speaker)) speakerColor = speaker.color;
            if (map.BackDoor != null && map.BackDoor.TryGetComponent(out door)) doorColor = door.color;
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
            if (rattle != null) Destroy(rattle);
            if (sound != null) Destroy(sound);
        }

        void ResetControls()
        {
            lastFloor = Floor;
            selected = 0;
            boardFirst = -1;
            notebook = boardOpen = false;
            shakeTime = -1;
            noticeUntil = 0;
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
            map.Phone.position = phoneOrigin + Vector3.right * (State.Active(Signal.PhoneBuzz) ? Mathf.Sin(Time.time * 55) * .04f : 0);
            if (fan != null && fan.sprite != null) fan.flipX = State.Wind;
            if (wings != null && !Paused && !State.Ended)
                wings.Rotate(0, 0, (State.Wind ? 600 : 180) * Time.deltaTime);
            bool neonOn = State.NeonAt >= 0;
            if (neon != null)
            {
                if (neonOnSprite != null && neonOffSprite != null)
                {
                    neon.sprite = neonOn ? neonOnSprite : neonOffSprite;
                    neon.color = neonColor;
                }
                else
                {
                    neon.color = neonOn ? neonColor : neonColor * new Color(.6f, .6f, .6f);
                }
            }
            if (neonSwitch != null && neonSwitchOnSprite != null && neonSwitchOffSprite != null)
            {
                neonSwitch.sprite = neonOn ? neonSwitchOnSprite : neonSwitchOffSprite;
            }
            if (speaker != null)
                speaker.color = State.SpeakerOff ? speakerColor * new Color(.55f, .55f, .55f) : speakerColor;
            if (door != null)
                door.color = State.BackDoorOpen ? doorColor * new Color(.5f, .5f, .5f) : doorColor;
        }

        void HandleControls()
        {
            var kb = Keyboard.current;
            if (kb == null || ghost == null) return;
            if (kb.hKey.wasPressedThisFrame) notebook = !notebook;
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
            if (kb.escapeKey.wasPressedThisFrame) boardOpen = notebook = false;
            nearby.Clear();
            Vector2 pos = ghost.transform.position;
            var stairs = Floor == 1 ? map.Stairs_1F : map.Stairs_2F;
            if (changed || Vector2.Distance(pos, stairs.position) <= 2.2f)
            {
                selected = 13; // PlayerFloorSwitcher owns Space in the stair trigger.
                boardOpen = false;
                return;
            }
            for (int i = 1; i < anchors.Length; i++)
            {
                if (anchors[i] == null || i == 13 || (i is 9 or 10) != (Floor == 2)) continue;
                if (Vector2.Distance(pos, anchors[i].position) <= 1.65f) nearby.Add(i);
            }
            if (!nearby.Contains(6)) boardOpen = false;
            if (!nearby.Contains(selected)) selected = nearby.Count == 0 ? 0 : nearby[0];
            if (nearby.Count > 1 && kb.tabKey.wasPressedThisFrame)
                selected = nearby[(nearby.IndexOf(selected) + 1) % nearby.Count];
            if (notebook || boardOpen || !kb.spaceKey.wasPressedThisFrame) return;
            switch (selected)
            {
                case 1: SetColdWind(!State.Wind); break;
                case 2: SkipSong(); break;
                case 3: SetSpeakerOff(true); break;
                case 4: StrengthenPunch(); break;
                case 5: SetNeon(true); break;
                case 6: boardOpen = true; boardFirst = -1; break;
                case 7: RollBall(); break;
                case 8: BuzzPhone(); break;
                case 9: SetRecordPlaying(!State.Record); break;
                case 10: ShakeCloset(); break;
                case 11: Notice("후드티 · " + HoodieStatus); break;
                case 12: Notice("펀치 · " + PunchStatus); break;
                case 14: if (CanRecover) ReturnBall(); else ToggleBackDoor(); break;
            }
        }

        string Prompt => selected switch
        {
            1 => State.Wind ? "선풍기 → 벽" : "선풍기 → 소파",
            2 => CanSkip ? "신나는 곡 틀기" : "지금은 곡을 넘길 수 없다",
            3 => State.SpeakerOff ? "스피커 꺼짐" : "스피커 끄기",
            4 => CanStrengthen ? "술병 기울이기" : PunchStatus,
            5 => CanNeon ? "네온 켜기" : State.NeonAt >= 0 ? "네온 켜짐" : $"재촬영까지 {State.PhotoAt - Now}분",
            6 => "칠판 · " + State.Schedule,
            7 => CanRoll ? "탁구공 굴리기" : State.Schedule,
            8 => CanBuzz ? "휴대폰 진동" : State.PhoneUsed ? "휴대폰 없음" : "진동 중",
            9 => State.Record ? "레코드 끄기" : "레코드 켜기",
            10 => CanShake ? "옷장 흔들기" : "이번 분에는 이미 흔들었다",
            11 => "후드티 살피기", 12 => "작업대 살피기", 13 => "계단 오르내리기",
            14 => CanRecover ? "공을 안으로 굴리기" : State.BackDoorOpen ? "뒷문 닫기" : "뒷문 열기",
            _ => ""
        };

        static void FillPanel(Rect rect)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0,
                Color.black, 0f, 0f);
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
            float left = 0, width = w, bar = 42;
            var cam = Camera.main;
            if (Floor == 1 && livingRoom != null && cam != null)
            {
                var bounds = livingRoom.bounds;
                Vector3 min = cam.WorldToScreenPoint(bounds.min);
                Vector3 max = cam.WorldToScreenPoint(bounds.max);
                left = Mathf.Max(0, min.x / scale);
                width = Mathf.Min(w, max.x / scale) - left;
                float margin = Mathf.Floor(Mathf.Min(min.y, Screen.height - max.y));
                if (margin > 0) bar = margin / scale;
            }
            void Panel(Rect rect, string text)
            {
                FillPanel(rect);
                label.fontSize = 15;
                while (label.fontSize > 9 && label.CalcHeight(new GUIContent(text), rect.width) > rect.height)
                    label.fontSize--;
                GUI.Label(rect, text, label);
                label.fontSize = 15;
            }
            string actions = "";
            foreach (var npc in guests)
            {
                string name = NameOf((PongPlayer)npc.identity);
                if (lastLineAt == Now && Speaker == npc.identity) name = $"<color=#FFD987>{name}</color>";
                actions += $"    {name} {npc.Floor}층 {npc.Action?.Title}";
            }
            Panel(new Rect(left, 0, width, bar - 2), $"<b>{State.Clock}</b>    {Loop}회차   {Floor}층     곡 {State.FastSongsLeft}/2    술병 {(State.BottleUsed ? 0 : 1)}    폰 {(State.PhoneUsed ? 0 : 1)}     H  기억 노트\n{actions}");
            FillPanel(new Rect(left, bar - 2, width, 2));
            float progress = Mathf.Clamp01((Now - Start) / (float)(Midnight - Start));
            GUI.DrawTexture(new Rect(left, bar - 2, width * progress, 2), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, false, 0, new Color32(255, 217, 135, 255), 0f, 0f);
            string bottom = selected == 0 ? "WASD / 방향키 이동" : $"Space   {Prompt}" + (nearby.Count > 1 ? "     Tab  다른 조작" : "");
            if (State.Listening) bottom += $"    ·    제스가 듣는 중  {State.ListenUntil - Now}분";
            if (Time.time < noticeUntil) bottom = notice;
            if (State.Ended) bottom = $"{State.Ending}   {LastDialogue}     Enter  새 회차";
            Panel(new Rect(left, h - bar, width, bar), bottom);
            if (!notebook && !boardOpen && !State.Ended && Camera.main != null)
            {
                for (int i = 0; i < nearby.Count; i++)
                {
                    int id = nearby[i];
                    if (id != selected) continue;
                    Vector3 p = Camera.main.WorldToScreenPoint(anchors[id].position) / scale;
                    GUI.Label(new Rect(p.x - 40, h - p.y - 15, 80, 30),
                        $"<color=#FFE491>〔 O{id:00} 〕</color>", label);
                }
            }
            if (notebook) DrawNotebook(w, h);
            else if (boardOpen) DrawBoard(w, h);
            GUI.matrix = matrix;
        }

        void DrawBoard(float w, float h)
        {
            var panel = new Rect(w / 2 - 310, h / 2 - 70, 620, 140);
            FillPanel(panel);
            GUILayout.BeginArea(panel, new GUIStyle { padding = GUI.skin.window.padding });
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

        static readonly string[] ClueNames =
        {
            "만취 수면", "휴대폰 소진", "얼룩 남음", "자정 회귀", "옷장 감시",
            "깨끗한 티", "후드티 대여", "마지막 공", "빈방 수색", "담요 배달"
        };

        string ClueText()
        {
            var found = new List<string>();
            int flags = (int)(Clues | State.Forks);
            for (int i = 0; i < ClueNames.Length; i++)
                if ((flags & (1 << i)) != 0) found.Add(ClueNames[i]);
            return found.Count == 0 ? "아직 없음" : string.Join(" · ", found);
        }

        void DrawNotebook(float w, float h)
        {
            var panel = new Rect(w / 2 - 360, 66, 720, h - 115);
            FillPanel(panel);
            GUILayout.BeginArea(panel, new GUIStyle { padding = GUI.skin.window.padding });
            GUILayout.Label($"기억 노트    발견 기록 {string.Join(", ", Discoveries)}", label);
            GUILayout.Label("단서  " + ClueText(), label);
            GUILayout.Label($"취기 {State.Drunkenness}  얼룩 {(State.Stained ? "있음" : "없음")}  후드티 {HoodieStatus}  바람 {State.ColdMinutes}분  담요 {(State.HasBlanket ? "있음" : "없음")}  ·  {State.Schedule}", label);
            if (GUILayout.Button($"엔딩 힌트   {hintLevel + 1} / 3", button)) hintLevel = (hintLevel + 1) % 3;
            GUILayout.Label(hintLevel switch
            {
                0 => "제이미 · 흰 티     맥스 · 마지막 공     제스 · 위층 음악     노아 · 찬바람",
                1 => "제이미 · 얼룩과 사진     맥스 · 열린 뒷문     제스 · 조용한 거실     노아 · 담요",
                _ => "후드티 없는 소파에서 소집 / 공 분실 후 폰 진동 / 빈 침대 앞에서 덜컹 / 바람 10분과 딜런의 경기"
            }, label);
            scroll = GUILayout.BeginScrollView(scroll);
            for (int i = Journal.Count - 1; i >= 0; i--) GUILayout.Label(Journal[i], label);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}

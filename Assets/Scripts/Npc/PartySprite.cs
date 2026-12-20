using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HouseParty
{
    // One direction per atlas row. Non-looping reactions never change the game clock or the route.
    [DisallowMultipleComponent]
    public sealed class PartySprite : MonoBehaviour
    {
        [Serializable] sealed class Sheet { public Row[] rows = null; }
        [Serializable] sealed class Row
        {
            public string clip = "", direction = "";
            public int fps = 0;
            public bool loop = false;
            [NonSerialized] public Sprite[] frames;
            // Noah only: the same row drawn without his headphones.
            [NonSerialized] public Sprite[] bare;
        }

        readonly Dictionary<(string clip, string direction), Row> rows = new();
        readonly Dictionary<(string outfit, string clip), string> variants = new();
        PartySimulationManager game;
        PartyNpc npc;
        SpriteRenderer view;
        Sprite[] ghostFrames;
        float ghostSample;
        int interactionFrame = -1;
        Row requested, playing, reaction;
        string facing = "down";
        Vector2 previous;
        float elapsed;
        int loop;

        static Sprite[] ReadGhostFrames(PlayerMove player)
        {
            var frames = player ? player.ghostFrames : null;
            if (frames == null || frames.Length != 12)
                throw new MissingReferenceException("PlayerMove에 유령 이미지 12장을 연결하세요.");
            string[] directions = { "front", "left", "back" };
            for (int i = 0; i < frames.Length; i++)
            {
                string name = $"ghost_{directions[i / 4]}0{i % 4 + 1}";
                if (!frames[i] || frames[i].name != name)
                    throw new MissingReferenceException($"PlayerMove의 유령 프레임 {i}번에 {name}을 연결하세요.");
            }
            return frames;
        }

        static Row[] ReadAtlas(string id)
        {
            string path = "PartySprites/" + id;
            var index = Resources.Load<TextAsset>(path + "_clips");
            if (!index) throw new MissingReferenceException(path + "_clips.json");
            var sprites = Resources.LoadAll<Sprite>(path).ToDictionary(s => s.name);
            var atlas = JsonUtility.FromJson<Sheet>(index.text).rows;
            foreach (var row in atlas)
            {
                row.frames = new Sprite[8];
                for (int i = 0; i < row.frames.Length; i++)
                {
                    string key = $"{row.clip}_{row.direction}_{i}";
                    if (!sprites.TryGetValue(key, out row.frames[i]))
                        throw new MissingReferenceException($"{path}/{key} 프레임을 확인하세요.");
                }
            }
            return atlas;
        }

#if UNITY_EDITOR
        public static int ValidateAtlas(PartyActor actor, PartyTables data)
        {
            if (actor.Id == "Me") return ReadGhostFrames(FindAnyObjectByType<PlayerMove>()).Length;
            var atlas = ReadAtlas(actor.SpriteId);
            var available = new HashSet<string>(atlas.Select(row => row.clip));
            var required = data.Actions.Where(a => a.Actor == actor.Id).SelectMany(a => a.Clips);
            foreach (string clip in required.Append("idle").Append("walk"))
                if (!available.Contains(clip)) throw new MissingReferenceException($"{actor.Id} / {clip}");
            return atlas.Sum(row => row.frames.Length);
        }
#endif

        void Awake()
        {
            try { Initialize(); }
            catch (Exception error)
            {
                enabled = false;
                Debug.LogException(error, this);
            }
        }

        void Initialize()
        {
            game = FindAnyObjectByType<PartySimulationManager>();
            npc = GetComponent<PartyNpc>();
            var placeholder = GetComponent<SpriteRenderer>();
            previous = transform.position;
            loop = game != null ? game.Loop : 0;
            if (!npc)
            {
                ghostFrames = ReadGhostFrames(GetComponent<PlayerMove>());
                view = placeholder;
                return;
            }

            string id = PartyActions.Data.Actors[(int)npc.identity].SpriteId;
            string[] prefixes = { "stain_", "hood_", "blanket_" };
            foreach (var row in ReadAtlas(id))
            {
                rows.Add((row.clip, row.direction), row);
                rows.TryAdd((row.clip, ""), row); // Single-direction gestures use the first supplied view.
                foreach (string prefix in prefixes)
                    if (row.clip.StartsWith(prefix, StringComparison.Ordinal))
                        variants[(prefix, row.clip.Substring(prefix.Length))] = row.clip;
            }

            if (npc.identity == Guest.Noah)
            {
                try
                {
                    foreach (var row in ReadAtlas(id + "_off"))
                        if (rows.TryGetValue((row.clip, row.direction), out var worn)) worn.bare = row.frames;
                }
                catch (Exception error)
                {
                    Debug.LogWarning("헤드폰을 벗은 노아 시트를 읽지 못했습니다. " + error.Message, this);
                }
            }

            // The old NPC boxes have a nonuniform scale and a per-guest tint. Keep the scene anchors,
            // material and sorting intact, with the actual art centred over the old footprint.
            view = new GameObject(id + " sprites").AddComponent<SpriteRenderer>();
            view.gameObject.layer = gameObject.layer;
            view.transform.SetParent(transform, false);
            float size = game ? game.characterScale : 1.53f;
            var scale = transform.lossyScale;
            view.transform.localScale = new Vector3(size / scale.x, size / scale.y, 1);
            view.transform.localPosition = new Vector3(0, -placeholder.bounds.extents.y / scale.y, 0);
            view.sortingLayerID = placeholder.sortingLayerID;
            view.sortingOrder = placeholder.sortingOrder;
            view.sharedMaterial = placeholder.sharedMaterial;
            view.sprite = rows[("idle", "down")].frames[0];
            placeholder.enabled = false;
        }

        void OnEnable()
        {
            if (ghostFrames != null) ResetGhost();
            if (npc != null && game != null) game.ActionStarted += OnAction;
        }

        void OnDisable()
        {
            if (npc != null && game != null) game.ActionStarted -= OnAction;
        }

        void OnAction(PartyNpc actor, string id)
        {
            if (actor != npc || actor.ActionId == id || id is "J10" or "M01" or "S30") return;
            React(PartyActions.Get(id).Clips[0]);
        }

        public void Interact(int objectId, Vector2 target)
        {
            if (!enabled || ghostFrames == null || PartyActions.Data.ObjectFor(objectId) == null) return;
            Face(target - (Vector2)transform.position);
            interactionFrame = Time.frameCount;
        }

        void ResetGhost()
        {
            facing = "down";
            ghostSample = 0;
            interactionFrame = -1;
            view.flipX = false;
            view.sprite = ghostFrames[0];
        }

        Sprite[] Frames(Row row) =>
            row.bare != null && game != null && game.State != null && game.State.CanHear ? row.bare : row.frames;

        // Cinematics turn the ghost toward the camera while the game is held.
        internal void FaceFront()
        {
            if (ghostFrames == null) return;
            facing = "down";
            ghostSample = 0;
            view.flipX = false;
            view.sprite = ghostFrames[0];
        }

        // Use input even at a wall. Interactions take priority over movement in the same frame.
        internal void FaceMovement(Vector2 input)
        {
            if (Time.frameCount != interactionFrame) Face(input);
        }

        void AnimateGhost()
        {
            if (game && game.Paused) return;
            // Let small objects show through when the ghost is directly over them.
            var tint = view.color;
            tint.a = Mathf.MoveTowards(tint.a, game && game.GhostOverTarget ? .5f : 1f, 4f * Time.deltaTime);
            view.color = tint;
            int start = facing == "down" ? 0 : facing == "up" ? 8 : 4;
            view.flipX = facing == "right";
            // The four source clips key frames 1, 2, 3, 4, 1 at samples 0, 10, 20, 30, 40 (60 Hz).
            ghostSample = (ghostSample + Time.deltaTime * 60) % 41;
            view.sprite = ghostFrames[start + (int)ghostSample / 10 % 4];
        }

        void Face(Vector2 delta)
        {
            if (delta.sqrMagnitude < .000001f) return;
            float x = Mathf.Abs(delta.x), y = Mathf.Abs(delta.y);
            string next = x > y || (ghostFrames != null && x == y)
                ? (delta.x > 0 ? "right" : "left") : (delta.y > 0 ? "up" : "down");
            if (ghostFrames != null && next != facing) ghostSample = 0;
            facing = next;
        }

        Row Resolve(string clip)
        {
            if (npc != null && game != null && game.State != null)
            {
                var s = game.State;
                string outfit = npc.identity switch
                {
                    Guest.Jamie when s.Hoodie == HoodieState.Jamie => "hood_",
                    Guest.Jamie when s.Stained => "stain_",
                    Guest.Noah when s.Blanket == BlanketState.Worn => "blanket_",
                    Guest.Noah when s.Hoodie == HoodieState.Noah && npc.ActionId != "N10" => "hood_",
                    _ => null
                };
                if (outfit != null && variants.TryGetValue((outfit, clip), out string variant)) clip = variant;
            }
            if (rows.TryGetValue((clip, facing), out var row) || rows.TryGetValue((clip, ""), out row))
                return row;
            Debug.LogError($"No sprite clip '{clip}' for {name}.", this);
            // Show the idle pose after one diagnostic for a bad table reference.
            return rows[(clip, "")] = rows[("idle", "down")];
        }

        void React(string clip)
        {
            reaction = Resolve(clip);
            elapsed = 0;
            requested = null;
        }

        string GuestClip(PartyState state)
        {
            if (npc.Action == null) return "idle";
            string id = npc.ActionId;
            // Opening scene: Dylan stands at the closet without his welcoming wave.
            if (game.InIntro && id == "D02" && !npc.Moving) return "idle";
            if (state.Ended && id == PartyActions.Data.Route(npc.identity)?.Open) return "shock";
            int left = npc.Until - state.Now;
            if (npc.Moving)
            {
                // Some one-minute actions finish on arrival. Show their gesture on the approach.
                bool arriving = npc.RemainingDistance <= .42f;
                switch (id)
                {
                    case "J41" when arriving: return "hood_on";
                    case "J52" when arriving: return "wipe";
                    case "D34": return "phone_run";
                    case "D70" when left == 1: return arriving ? "give" : "carry";
                    case "D21" when left > 1: return "carry";
                    case "M14" when arriving: return "reach";
                    case "S61" when !arriving: return "blocked";
                    case "D30" or "N10" or "N15" or "N22" or "N26" or "N27" or "J73" or "M45" or "S12" or "S13" or "S20" or "S63" or "M02" or "M40" or "M43" when arriving:
                        return npc.Action.Clips[0];
                }
                return "walk";
            }
            if (id == "M14")
            {
                if (state.Retrieval == RetrievalStep.Place)
                {
                    Face((Vector2)game.Map.BeerPongTable.position - npc.Position);
                    return "reach";
                }
                return "pickup";
            }
            return id switch
            {
                "J60" => "talk",
                "D50" => "guard",
                "D70" or "D21" => "give",
                "M03" when state.InMatch(PongPlayer.Max) => "play",
                "N01" when state.Cold >= 2 => "shiver",
                "N01" when game.SofaTaken => "idle",
                _ => npc.Action.Clips[0]
            };
        }

        string FollowUp(string clip) => clip switch
        {
            "camera" => "flash",
            "switch" when npc.ActionId == "S13" => "dj",
            "toast" or "stain_toast" when npc.ActionId == "J14" => "drink",
            "spill" or "hood_off" when npc.identity == Guest.Jamie => "stain_idle",
            "hood_on" when npc.identity == Guest.Noah => "hood_sit",
            "photo" or "hood_photo" or "stain_photo" or "sit_photo" or "hood_sit_photo"
                or "blanket_sit_photo" or "open" or "stain_open" or "hood_open" or "shock"
                or "stain_shock" or "hood_shock" or "flash" => clip,
            _ => "idle"
        };

        void LateUpdate()
        {
            if (game != null && game.Loop != loop)
            {
                if (ghostFrames != null) ResetGhost();
                else reaction = requested = null;
                loop = game.Loop;
            }
            if (ghostFrames != null)
            {
                AnimateGhost();
                return;
            }
            Vector2 position = transform.position;
            Vector2 delta = position - previous;
            previous = position;
            var state = game != null ? game.State : null;
            if (game == null || !game.Paused || game.InCinematic) elapsed += Time.deltaTime;
            if (reaction != null && elapsed * reaction.fps < 8 && state?.Ended != true)
            {
                view.sprite = Frames(reaction)[(int)(elapsed * reaction.fps)];
                return;
            }
            reaction = null;
            if (delta.sqrMagnitude < 16) Face(delta);
            string clip = state != null ? GuestClip(state) : delta.sqrMagnitude > .000001f ? "walk" : "idle";
            if (clip == "play") facing = position.x < game.Map.BeerPongTable.position.x ? "right" : "left";
            var row = Resolve(clip);
            if (row != requested)
            {
                requested = playing = row;
                elapsed = 0;
            }
            if (!playing.loop && elapsed * playing.fps >= 8)
            {
                string next = FollowUp(playing.clip);
                if (next != playing.clip)
                {
                    playing = Resolve(next);
                    elapsed = 0;
                }
            }
            int frame = (int)(elapsed * playing.fps);
            view.sprite = Frames(playing)[playing.loop ? frame % 8 : Mathf.Min(frame, 7)];
        }
    }
}

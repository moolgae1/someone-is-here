using System.Collections.Generic;
using UnityEngine;
using static HouseParty.Guest;

namespace HouseParty
{
    public sealed partial class PartySimulationManager
    {
        readonly List<Sprite> roomArt = new();
        readonly List<Object> roomLayers = new();
        readonly Sprite[] openWindows = new Sprite[4];
        readonly Sprite[] snowfall = new Sprite[12];
        SpriteRenderer windowGlass, snow, breeze, frontDoorView;
        SpriteRenderer carriedItem, storedBlanket, storedTee, redCup, headphones, dryingHeadphones, tvView;
        Sprite headphonesDrying;
        // One art pixel of the supplied props, in world units (1 / 27.57).
        const float PropPixelsPerUnit = 27.57f;
        SpriteRenderer sofaHoodie, movingHoodie, noahView, jamieView, closetOpen;
        Sprite doorShut, doorAjar, blanketArt, teeArt, cupFull, cupSpilt, headphonesDry, headphonesWet;
        SpriteRenderer ActiveHoodieView { get; set; }

        // All coordinates are top left, in the same pixel grid as the 48 px characters.
        sealed class RoomPixels
        {
            readonly int w, h;
            readonly Color32[] pixels;

            public RoomPixels(int width, int height)
            {
                w = width;
                h = height;
                pixels = new Color32[w * h];
            }

            public void Box(int x, int y, int width, int height, int rgb)
            {
                var color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                for (int row = y; row < y + height; row++)
                    for (int col = x; col < x + width; col++)
                        pixels[(h - row - 1) * w + col] = color;
            }

            public Sprite Bake(string title, List<Sprite> owned, float ppu = 32)
            {
                var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    name = title, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
                };
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                var sprite = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(.5f, .5f),
                    ppu, 0, SpriteMeshType.FullRect);
                sprite.name = title;
                owned.Add(sprite);
                return sprite;
            }
        }

        SpriteRenderer RoomLayer(Transform parent, Sprite sprite, int order, string child = null)
        {
            var target = parent;
            if (child != null)
            {
                target = new GameObject(child).transform;
                target.SetParent(parent, false);
            }
            var view = target.gameObject.AddComponent<SpriteRenderer>();
            view.sharedMaterial = sofaHoodie.sharedMaterial;
            view.sortingLayerID = sofaHoodie.sortingLayerID;
            view.sortingOrder = order;
            view.sprite = sprite;
            roomLayers.Add(child == null ? (Object)view : target.gameObject);
            return view;
        }

        void InitRoomProps()
        {
            sofaHoodie = map.Hoodie.GetComponent<SpriteRenderer>();
            movingHoodie = RoomLayer(transform, sofaHoodie.sprite, 1, "Hoodie in use");
            // The cabinet in the upstairs hallway holds what Dylan fetches for blocked guests.
            blanketArt = BlanketArt();
            teeArt = TeeArt();
            carriedItem = RoomLayer(transform, blanketArt, 1, "Dylan's errand");
            storedBlanket = RoomLayer(map.HallCabinet, blanketArt, -3, "Blanket in storage");
            storedBlanket.transform.localPosition = new Vector3(-.38f, -.53f, 0);
            storedTee = RoomLayer(map.HallCabinet, teeArt, -3, "Spare tee in storage");
            storedTee.transform.localPosition = new Vector3(.44f, -.55f, 0);

            // O20 and O21 share the anchor beside the table (formerly the spare hanger).
            // Supplied art when present, the old code-drawn props otherwise.
            cupFull = PropArt("cup_full") ?? CupArt(false);
            cupSpilt = PropArt("cup_spilled") ?? CupArt(true);
            headphonesDry = PropArt("headphones_dry") ?? HeadphoneArt(false);
            headphonesWet = PropArt("headphones_wet") ?? HeadphoneArt(true);
            headphonesDrying = PropArt("headphones_drying") ?? headphonesWet;

            // The cup stands on the floor by Noah's feet at the table, the headphones beside it.
            // Only the drying headphones go somewhere else.
            map.CupSpot = new GameObject("Red cup spot").transform;
            map.CupSpot.SetParent(map.SpareHanger.parent, true);
            map.CupSpot.position = map.SpareHanger.position;
            roomLayers.Add(map.CupSpot.gameObject);
            redCup = RoomLayer(map.CupSpot, cupFull, -1);
            headphones = RoomLayer(map.CupSpot, headphonesDry, 0, "Noah's headphones");
            headphones.transform.localPosition = new Vector3(.42f, -.06f, 0);
            // Soaked headphones dry on the side table by the stairs.
            dryingHeadphones = RoomLayer(map.CoffeeTable, headphonesDrying, 1, "Headphones drying");
            dryingHeadphones.transform.position = map.CoffeeTable.position + new Vector3(-.3f, .95f, 0);
            dryingHeadphones.transform.localScale = InverseScale(map.CoffeeTable);
            dryingHeadphones.enabled = false;

            // The TV stands in front of the sofa with its back to the camera, 80 % of the sofa's width.
            var tvArt = PropArt("tv_back");
            if (tvArt)
            {
                var tv = new GameObject("TV");
                tv.transform.SetParent(map.Sofa.parent, true);
                tv.transform.position = new Vector3(map.Sofa.position.x, map.Sofa.position.y - 3.26f, map.Sofa.position.z);
                roomLayers.Add(tv);
                tvView = tv.AddComponent<SpriteRenderer>();
                tvView.sharedMaterial = sofaHoodie.sharedMaterial;
                tvView.sortingLayerID = sofaHoodie.sortingLayerID;
                tvView.sortingOrder = -1;
                tvView.sprite = tvArt;
                map.Tv = tv.transform;
                map.AddFurniture(tv.transform);
            }

            // The closet is painted shut. Its open door is laid over it once someone opens it.
            var openArt = Resources.Load<Texture2D>("Party/ClosetOpen");
            var closet = map.Closet_2F.GetComponent<SpriteRenderer>();
            if (openArt && closet && closet.sprite)
            {
                openArt.filterMode = closet.sprite.texture.filterMode;
                var open = Sprite.Create(openArt, new Rect(0, 0, openArt.width, openArt.height), new Vector2(.5f, .5f),
                    openArt.width / (closet.sprite.rect.width / closet.sprite.pixelsPerUnit));
                open.name = "Open closet";
                closetOpen = RoomLayer(map.Closet_2F, open, closet.sortingOrder + 1, "Open closet door");
                closetOpen.sortingLayerID = closet.sortingLayerID;
                closetOpen.sharedMaterial = closet.sharedMaterial;
                closetOpen.enabled = false;
            }

            doorShut = FrontDoorArt(false);
            doorAjar = FrontDoorArt(true);
            // The front door is no longer drawn. Dylan still walks out of the bottom of the room.
            var gap = new RoomPixels(32, 6);
            gap.Box(0, 0, 32, 3, 0x301e26);
            gap.Box(2, 1, 28, 2, 0x190f1b);
            RoomLayer(map.FridgeGapAnchor, gap.Bake("Fridge gap", roomArt), 0);

            // Keep the existing moon and panes when shut. A clear renderer still supplies
            // the glow mask. Snow is a separate layer behind the open casements.
            for (int i = 0; i < 3; i++) openWindows[i] = WindowArt(i);
            openWindows[3] = openWindows[1];
            for (int i = 0; i < snowfall.Length; i++) snowfall[i] = SnowArt(i);
            windowGlass = RoomLayer(map.Window, openWindows[0], -8);
            snow = RoomLayer(map.Window, snowfall[0], -7, "Snow falling behind glass");
            breeze = RoomLayer(map.Window, WindArt(), -1, "Window draft");
        }

        void DisposeRoomProps()
        {
            foreach (var layer in roomLayers) if (layer) Destroy(layer);
            roomLayers.Clear();
            foreach (var sprite in roomArt)
            {
                Destroy(sprite.texture);
                Destroy(sprite);
            }
            roomArt.Clear();
        }

        SpriteRenderer ActorArt(Guest actor, ref SpriteRenderer cached)
        {
            // PartySprite installs its child in Start, after the manager's OnEnable.
            if (!cached)
            {
                var child = this[actor].transform.Find(PartyActions.Data.Actors[(int)actor].SpriteId + " sprites");
                if (child) cached = child.GetComponent<SpriteRenderer>();
            }
            return cached;
        }

        void UpdateRoomProps()
        {
            if (closetOpen) closetOpen.enabled = State.Ended;
            float time = (float)TimeInMinutes;
            windowGlass.sprite = openWindows[(int)(time * 8) % 4];
            windowGlass.color = State.WindowOpen ? Color.white : Color.clear;
            snow.sprite = snowfall[(int)(time * 16) % snowfall.Length];
            snow.color = new Color(.86f, .95f, 1, State.WindowOpen ? .9f : .55f);
            breeze.enabled = State.WindowOpen;
            if (State.WindowOpen)
            {
                float t = Mathf.Repeat(time * 1.25f, 1);
                breeze.transform.localPosition = new Vector3(-.22f + .55f * t, -.24f - .73f * t, 0);
                breeze.color = new Color(.83f, .98f, 1, .22f * Mathf.Sin(Mathf.PI * t));
            }

            var dylan = this[Dylan];
            bool passing = dylan.ActionId is "D34" or "D36" &&
                Vector2.Distance(dylan.Position, map.FrontDoor.position) < 1.26f;
            if (frontDoorView) frontDoorView.sprite = passing ? doorAjar : doorShut;
            // D70: Dylan comes back down with the blanket or the tee in his hands.
            bool delivering = dylan.ActionId == "D70" && dylan.Until - Now <= 1;
            bool blanketOut = delivering && State.Errands.Contains(Noah);
            carriedItem.enabled = delivering;
            if (delivering)
            {
                carriedItem.sprite = blanketOut ? blanketArt : teeArt;
                carriedItem.transform.position = dylan.transform.position + new Vector3(.13f, .04f, 0);
            }
            storedBlanket.enabled = !State.HasBlanket && !blanketOut;

            redCup.sprite = State.CupSpilt ? cupSpilt : cupFull;
            headphones.enabled = State.Headphones == HeadphoneState.Table;
            dryingHeadphones.enabled = State.Headphones == HeadphoneState.Drying;
            if (tvView) tvView.color = State.TvOn ? Color.white : new Color(.78f, .78f, .82f, 1);
            UpdateHoodieArt();
        }

        void UpdateHoodieArt()
        {
            // O11 is one item. The body's atlas already includes the worn version.
            var state = State.Hoodie;
            movingHoodie.enabled = state == HoodieState.Cover;
            ActiveHoodieView = state switch
            {
                HoodieState.Sofa => sofaHoodie,
                HoodieState.Noah => ActorArt(Noah, ref noahView),
                HoodieState.Jamie => ActorArt(Jamie, ref jamieView),
                _ => movingHoodie
            };
            if (!movingHoodie.enabled) return;
            movingHoodie.transform.position = this[Jamie].transform.position + new Vector3(0, -.10f, 0);
            Vector3 size = sofaHoodie.transform.lossyScale;
            movingHoodie.transform.localScale = new Vector3(size.x * 1.47f, size.y * .82f, 1);
        }

        // Props supplied as PNGs in Resources/Party/Props.
        Sprite PropArt(string file)
        {
            var art = Resources.Load<Texture2D>("Party/Props/" + file);
            if (!art) return null;
            art.filterMode = FilterMode.Point;
            var sprite = Sprite.Create(art, new Rect(0, 0, art.width, art.height), new Vector2(.5f, .5f), PropPixelsPerUnit);
            sprite.name = file;
            return sprite;
        }

        static Vector3 InverseScale(Transform parent)
        {
            var s = parent.lossyScale;
            return new Vector3(s.x == 0 ? 1 : 1 / s.x, s.y == 0 ? 1 : 1 / s.y, 1);
        }

        Sprite CupArt(bool spilt)
        {
            const int ink = 0x361c28, red = 0xd23c3c, dark = 0x8f2233, rim = 0xffe9e0, drink = 0xf2a23a;
            if (!spilt)
            {
                var p = new RoomPixels(10, 13);
                p.Box(0, 0, 10, 13, ink);
                p.Box(1, 1, 8, 11, red);
                p.Box(1, 1, 8, 2, rim);
                p.Box(2, 2, 6, 1, drink);
                p.Box(6, 3, 3, 9, dark);
                p.Box(2, 9, 6, 3, dark);
                return p.Bake("Red cup", roomArt);
            }
            var q = new RoomPixels(22, 10);
            q.Box(0, 2, 13, 8, ink);
            q.Box(1, 3, 11, 6, red);
            q.Box(10, 3, 2, 6, rim);
            q.Box(1, 6, 9, 3, dark);
            q.Box(12, 6, 10, 4, 0x7a4a1c);
            q.Box(13, 7, 8, 2, drink);
            return q.Bake("Spilt cup", roomArt);
        }

        Sprite HeadphoneArt(bool wet)
        {
            var p = new RoomPixels(14, 11);
            const int ink = 0x241a2e, band = 0x4b4f6b, pad = 0x9aa3c7;
            p.Box(2, 0, 10, 3, ink);
            p.Box(3, 1, 8, 1, band);
            p.Box(0, 2, 4, 9, ink);
            p.Box(10, 2, 4, 9, ink);
            p.Box(1, 4, 2, 6, wet ? 0xf2a23a : pad);
            p.Box(11, 4, 2, 6, wet ? 0xf2a23a : pad);
            if (wet)
            {
                p.Box(5, 8, 1, 2, 0xf2a23a);
                p.Box(8, 9, 1, 2, 0xf2a23a);
            }
            return p.Bake(wet ? "Wet headphones" : "Headphones", roomArt);
        }

        Sprite TeeArt()
        {
            var p = new RoomPixels(18, 12);
            const int ink = 0x2b1c2a, cloth = 0xe9edf5, shade = 0xb9c2d6;
            p.Box(0, 1, 18, 5, ink);
            p.Box(3, 0, 12, 12, ink);
            p.Box(1, 2, 16, 3, cloth);
            p.Box(4, 1, 10, 10, cloth);
            p.Box(7, 1, 4, 2, shade);
            p.Box(4, 9, 10, 2, shade);
            return p.Bake("Folded tee", roomArt);
        }

        Sprite BlanketArt()
        {
            // Noah's blanket_idle and blanket_walk use these red and gold bands.
            var p = new RoomPixels(22, 14);
            p.Box(0, 4, 22, 9, 0x301629);
            p.Box(1, 2, 20, 12, 0x301629);
            p.Box(3, 0, 16, 3, 0x301629);
            p.Box(2, 3, 18, 10, 0x85273a);
            p.Box(3, 1, 16, 5, 0xb33b35);
            p.Box(1, 5, 20, 3, 0xcd482e);
            p.Box(1, 9, 19, 1, 0x541d2c);
            for (int x = 3; x < 20; x += 5)
            {
                p.Box(x, 2, 1, 4, 0xfb9860);
                p.Box(x, 6, 2, 2, 0xffda72);
                p.Box(x, 11, 2, 1, 0xf09048);
            }
            p.Box(2, 4, 18, 1, 0xffc462);
            p.Box(2, 10, 18, 1, 0xd65a39);
            return p.Bake("Folded blanket", roomArt);
        }

        Sprite FrontDoorArt(bool open)
        {
            var p = new RoomPixels(70, 21);
            const int edge = 0x281522, trim = 0x8b4b2b;
            p.Box(0, 0, 70, 21, edge);
            p.Box(1, 1, 68, 19, trim);
            p.Box(3, 2, 64, 18, 0x351d26);
            p.Box(4, 3, 62, 16, open ? 0x233451 : 0x673320);
            if (open)
            {
                p.Box(5, 3, 60, 3, 0x59708b);
                p.Box(7, 3, 56, 1, 0x97b9cf);
                for (int i = 0; i < 6; i++)
                    p.Box(6 + 10 * i, 7 + (i * 5 % 11), 2, 1, 0xd8f7ff);
            }
            else
            {
                for (int x = 6; x < 62; x += 30)
                {
                    p.Box(x, 5, 28, 11, edge);
                    p.Box(x + 1, 6, 26, 9, trim);
                    p.Box(x + 2, 6, 25, 1, 0xbc7139);
                }
                p.Box(55, 8, 6, 5, edge);
                p.Box(56, 8, 4, 4, 0xc7883d);
                p.Box(56, 8, 3, 2, 0xffda73);
            }
            return p.Bake(open ? "Outside" : "Front door", roomArt);
        }

        Sprite WindowArt(int sway)
        {
            var p = new RoomPixels(60, 33);
            p.Box(0, 0, 60, 33, 0x301d2b);
            p.Box(1, 1, 58, 31, 0x844a37);
            p.Box(2, 2, 56, 28, 0x182844);
            p.Box(2, 9, 56, 20, 0x203965);
            p.Box(2, 16, 56, 12, 0x2b5080);
            p.Box(2, 23, 56, 6, 0x416797);
            p.Box(37, 4, 6, 8, 0x8dc6e0);
            p.Box(36, 5, 8, 6, 0x8dc6e0);
            p.Box(36, 5, 6, 5, 0xcceefa);
            for (int x = 4; x < 58; x += 7)
            {
                int height = 6 + x * 13 % 9;
                for (int i = 0; i < height; i++)
                {
                    int half = i / 3;
                    p.Box(x - half, 29 - height + i, 2 * half + 1, 1, i % 5 == 0 ? 0x658fab : 0x132844);
                }
            }
            p.Box(2, 28, 56, 2, 0x99c8df);
            p.Box(2, 31, 56, 1, 0xc98654);
            // Open casements expose the sky, with a three-frame wave along both curtains.
            for (int y = 1; y < 31; y++)
            {
                int width = 2 + Mathf.Abs(y - 20) / 6 + (y > 20 ? (y - 20) * sway / 5 : 0);
                int edge = 8 + Mathf.Abs(y - 16) / 4;
                for (int side = 0; side < 2; side++)
                {
                    p.Box(side == 0 ? 1 : 59 - edge, y, edge, 1, 0x563338);
                    p.Box(side == 0 ? 1 : 61 - edge, y, edge - 2, 1, 0x304569);
                    p.Box(side == 0 ? 0 : 58 - width, y, width + 2, 1, 0x734134);
                    p.Box(side == 0 ? 0 : 59 - width, y, width + 1, 1, 0xbc7954);
                    p.Box(side == 0 ? 1 : 59 - width, y, width - 1, 1, 0xf1ba85);
                }
            }
            return p.Bake("Snowy window", roomArt);
        }

        Sprite SnowArt(int frame)
        {
            var p = new RoomPixels(60, 33);
            // A full cycle spans the glass in both directions.
            for (int i = 0; i < 43; i++)
            {
                int x = 12 + (i * 13 + frame * 3) % 36;
                int y = 3 + (i * 23 + i * i / 3 + 2 * frame) % 24;
                p.Box(x, y, i % 6 == 0 ? 2 : 1, i % 4 == 0 ? 2 : 1, i % 3 == 0 ? 0xe6fbff : 0x9bc7ec);
            }
            return p.Bake("Snowfall", roomArt);
        }

        Sprite WindArt()
        {
            var p = new RoomPixels(26, 21);
            const int ice = 0xffffff;
            p.Box(2, 6, 13, 2, ice);
            p.Box(14, 5, 2, 2, ice);
            p.Box(15, 2, 2, 4, ice);
            p.Box(14, 1, 2, 2, ice);
            p.Box(10, 0, 5, 2, ice);
            p.Box(9, 1, 2, 3, ice);
            p.Box(0, 10, 23, 2, ice);
            p.Box(22, 9, 3, 2, ice);
            p.Box(24, 5, 2, 5, ice);
            p.Box(23, 4, 2, 2, ice);
            p.Box(20, 3, 4, 2, ice);
            p.Box(19, 4, 2, 4, ice);
            p.Box(4, 14, 13, 2, ice);
            p.Box(16, 15, 2, 2, ice);
            p.Box(17, 16, 2, 3, ice);
            p.Box(16, 18, 2, 2, ice);
            p.Box(12, 19, 5, 2, ice);
            p.Box(11, 17, 2, 3, ice);
            return p.Bake("Cold breeze", roomArt);
        }
    }
}

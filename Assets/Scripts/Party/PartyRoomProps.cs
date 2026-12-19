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
        SpriteRenderer windowGlass, snow, breeze, frontDoorView, wallHanger, spareHanger;
        SpriteRenderer movingHanger, foldedBlanket, carriedBlanket, storedBlanket, storedHanger;
        SpriteRenderer sofaHoodie, movingHoodie, noahView, jamieView;
        Sprite doorShut, doorAjar, wallHook, fullHanger;
        SpriteRenderer ActiveHoodieView { get; set; }
        SpriteRenderer ActiveBlanketView { get; set; }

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
            wallHook = HangerArt(true, false);
            fullHanger = HangerArt(true, true);
            var wire = HangerArt(false, true);
            wallHanger = RoomLayer(map.Hanger, fullHanger, -4);
            spareHanger = RoomLayer(map.SpareHanger, wire, -1);
            movingHanger = RoomLayer(transform, wire, 1, "Carried hanger");

            var blanket = BlanketArt();
            foldedBlanket = RoomLayer(map.Blanket, blanket, -2);
            carriedBlanket = RoomLayer(transform, blanket, 1, "Dylan's blanket");
            RoomLayer(map.Nightstand, DrawerArt(29), -5);
            RoomLayer(map.HallCabinet, DrawerArt(42), -5);
            storedBlanket = RoomLayer(map.HallCabinet, blanket, -3, "Blanket in storage");
            storedBlanket.transform.localPosition = new Vector3(-.28f, .31f, 0);
            storedHanger = RoomLayer(map.HallCabinet, wire, -3, "Spare hanger in storage");
            storedHanger.transform.localPosition = new Vector3(.32f, .27f, 0);
            storedHanger.transform.localScale = new Vector3(.78f, .78f, 1);

            doorShut = FrontDoorArt(false);
            doorAjar = FrontDoorArt(true);
            frontDoorView = RoomLayer(map.FrontDoor, doorShut, -6);
            var gap = new RoomPixels(32, 6);
            gap.Box(0, 0, 32, 3, 0x301e26);
            gap.Box(2, 1, 28, 2, 0x190f1b);
            RoomLayer(map.FridgeGapAnchor, gap.Bake("Fridge gap", roomArt), 0);

            // Keep the existing moon and panes when shut. A clear renderer still supplies
            // the outline mask. Snow is a separate layer behind the open casements.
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
            frontDoorView.sprite = passing ? doorAjar : doorShut;
            bool delivering = dylan.Until - Now <= 1;
            bool hasBlanket = dylan.ActionId == "D70" && delivering && !State.HasBlanket;
            carriedBlanket.enabled = hasBlanket;
            if (hasBlanket) carriedBlanket.transform.position = dylan.transform.position + new Vector3(.13f, .04f, 0);
            storedBlanket.enabled = !State.HasBlanket && !hasBlanket;
            foldedBlanket.enabled = State.Blanket == BlanketState.Folded;
            ActiveBlanketView = State.Blanket == BlanketState.Worn ? ActorArt(Noah, ref noahView) :
                hasBlanket ? carriedBlanket : foldedBlanket;

            var max = this[Max];
            bool usingHanger = max.ActionId == "M14" || (max.ActionId == "M21" && State.SpareHanger);
            bool bringingSpare = dylan.ActionId == "D71" && delivering && !State.SpareHanger;
            storedHanger.enabled = !State.SpareHanger && !bringingSpare;
            spareHanger.enabled = State.SpareHanger && (!usingHanger || State.HangerInUse);
            wallHanger.sprite = State.HangerInUse ? wallHook : fullHanger;
            movingHanger.enabled = usingHanger || bringingSpare;
            if (movingHanger.enabled)
            {
                Vector3 hand = (bringingSpare ? dylan : max).transform.position + new Vector3(.29f, 0, 0);
                // During M14 the ball's transform follows the pull out of the gap.
                float lean = !usingHanger || State.Ball != BallState.UnderFridge ? 0 :
                    Mathf.Clamp01((1.42f - Vector2.Distance(max.Position, map.FridgeGap)) * 1.22f);
                movingHanger.transform.position = Vector3.Lerp(hand,
                    map.PingPongBall.position + new Vector3(.15f, -.16f, 0), lean);
                movingHanger.transform.rotation = Quaternion.Euler(0, 0, 14 + 32 * lean);
            }
            UpdateHoodieArt();
        }

        void UpdateHoodieArt()
        {
            // O11 is one item. The body's atlas already includes the worn version.
            var state = State.Hoodie;
            movingHoodie.enabled = state is HoodieState.Held or HoodieState.Hanger or HoodieState.Cover;
            ActiveHoodieView = state switch
            {
                HoodieState.Sofa => sofaHoodie,
                HoodieState.Noah => ActorArt(Noah, ref noahView),
                HoodieState.Jamie => ActorArt(Jamie, ref jamieView),
                _ => movingHoodie
            };
            if (!movingHoodie.enabled) return;
            movingHoodie.transform.position = state switch
            {
                HoodieState.Hanger => map.Hanger.position + new Vector3(0, -.29f, 0),
                HoodieState.Cover => this[Jamie].transform.position + new Vector3(0, -.10f, 0),
                _ => this[Noah].transform.position + new Vector3(.28f, 0, 0)
            };
            movingHoodie.sortingOrder = state == HoodieState.Hanger ? -2 : 1;
            Vector3 size = sofaHoodie.transform.lossyScale;
            movingHoodie.transform.localScale = state == HoodieState.Cover ?
                new Vector3(size.x * 1.47f, size.y * .82f, 1) : size;
        }

        Sprite HangerArt(bool mounted, bool wire)
        {
            var p = new RoomPixels(24, 19);
            const int ink = 0x361c28, brass = 0xbd713d, gold = 0xffcf75;
            if (mounted)
            {
                p.Box(7, 0, 10, 6, ink);
                p.Box(8, 1, 8, 4, 0x814024);
                p.Box(9, 1, 6, 1, brass);
                p.Box(10, 3, 4, 4, ink);
                p.Box(11, 3, 2, 3, gold);
            }
            if (wire)
            {
                p.Box(9, 2, 6, 3, ink);
                p.Box(8, 3, 3, 3, ink);
                p.Box(13, 3, 3, 4, ink);
                p.Box(11, 6, 4, 4, ink);
                p.Box(10, 3, 4, 1, gold);
                p.Box(9, 4, 1, 2, brass);
                p.Box(14, 4, 1, 2, gold);
                p.Box(12, 6, 2, 1, gold);
                p.Box(12, 7, 1, 3, brass);
                for (int i = 0; i <= 10; i++)
                {
                    int y = 9 + i * 6 / 10;
                    p.Box(10 - i, y, 4, 3, ink);
                    p.Box(10 + i, y, 4, 3, ink);
                }
                p.Box(1, 16, 22, 3, ink);
                p.Box(2, 17, 20, 1, brass);
                for (int i = 0; i <= 10; i++)
                {
                    int y = 10 + i * 6 / 10;
                    p.Box(11 - i, y, 2, 1, gold);
                    p.Box(11 + i, y, 2, 1, gold);
                }
            }
            return p.Bake(mounted ? "Wall hanger" : "Spare hanger", roomArt);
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

        Sprite DrawerArt(int w)
        {
            var p = new RoomPixels(w, 26);
            const int edge = 0x351727, wood = 0x944323, light = 0xd97630;
            p.Box(2, 6, w - 4, 18, edge);
            p.Box(2, 24, 4, 2, edge);
            p.Box(w - 6, 24, 4, 2, edge);
            p.Box(3, 9, w - 6, 14, wood);
            for (int y = 10; y <= 16; y += 6)
            {
                p.Box(4, y, w - 8, 6, edge);
                p.Box(5, y, w - 10, 5, 0xae552a);
                p.Box(5, y, w - 10, 1, light);
                p.Box(w / 2 - 2, y + 1, 5, 3, 0x6b2f20);
                p.Box(w / 2 - 1, y + 1, 3, 2, 0xffbe46);
                p.Box(w / 2 - 1, y + 1, 2, 1, 0xffed91);
            }
            for (int y = 0; y < 10; y++)
            {
                int inset = Mathf.Max(0, 3 - y / 2);
                p.Box(inset, y, w - 2 * inset, 1, edge);
                if (y > 0 && y < 9)
                    p.Box(inset + 1, y, w - 2 * inset - 2, 1, y == 6 ? 0xffb753 : y < 6 ? light : wood);
            }
            return p.Bake("Wooden drawers", roomArt);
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

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Phase = HouseParty.TrueEndingSequence.Phase;

namespace HouseParty
{
    public sealed partial class PartySimulationManager
    {
        static bool replayRequested;
        TrueEndingSequence epilogue;
        Texture2D bedroom, vignette;
        AudioClip doorClip, impactClip;
        Sprite[] dylanIdle, dylanTalk, samIdle, samTalk;
        GUIStyle epName, epText, epHint;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearReplayRequest() => replayRequested = false;

        // The title has no room of its own. Reuse the gameplay scene's upstairs artwork.
        internal static void ReplayTrueEnding()
        {
            if (replayRequested || !PartyProgress.TrueEndingUnlocked) return;
            replayRequested = true;
            SceneManager.LoadSceneAsync("SampleScene");
        }

        bool TakeTrueEndingReplay()
        {
            if (!replayRequested) return false;
            replayRequested = false;
            if (!PartyProgress.TrueEndingUnlocked) return false;
            StartTrueEnding(true);
            return true;
        }

        void SaveDiscovery()
        {
            // The epilogue now starts from the collected-ending card (PartyEnding), after the comic.
            PartyProgress.Record(State.Ending);
        }

        void StartTrueEnding(bool replay)
        {
            cine = Cine.TrueEnding;
            endStage = EndStage.None;
            clockHeld = true;
            clockIn = 0;
            epilogue = new TrueEndingSequence(replay);
            notebook = boardOpen = statusOpen = shakeAgain = false;
            popup = 0;
            effects?.Hide();
            if (sound) sound.Stop();
            // The normal discovery is captioned here even if the camera is on the other floor.
            FindAnyObjectByType<UI.SpeechBubbleController>()?.HideAll();

            bedroom = map.Closet_2F.GetComponent<SpriteRenderer>().sprite.texture;
            var dylan = Resources.LoadAll<Sprite>("PartySprites/dylan");
            var sam = Resources.LoadAll<Sprite>("PartySprites/max");
            dylanIdle = FramesFor(dylan, "idle_right");
            dylanTalk = FramesFor(dylan, "talk_right");
            samIdle = FramesFor(sam, "idle_left");
            samTalk = FramesFor(sam, "talk_right"); // mirrored and drawn in solid black
            vignette = BedroomShade();
            doorClip = EndingClip("Door latch", MakeDoorOpen);
            impactClip = EndingClip("Impact", MakeImpact);
            // Replay starts directly on black, skipping the last discovery.
            if (replay) PlayDoorOpen();
        }

        static AudioClip EndingClip(string name, System.Func<int, float[]> generate)
        {
            const int rate = 44100;
            var samples = generate(rate);
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void PlayDoorOpen()
        {
            if (sound && doorClip) sound.PlayOneShot(doorClip, sfxVolume);
        }

        static Sprite[] FramesFor(Sprite[] sheet, string row)
        {
            var frames = new Sprite[8];
            for (int i = 0; i < frames.Length; ++i)
            {
                var id = row + "_" + i;
                frames[i] = System.Array.Find(sheet, s => s.name == id);
                if (!frames[i]) throw new MissingReferenceException("진엔딩 프레임 누락: " + id);
            }
            return frames;
        }

        void UpdateTrueEnding()
        {
            if (loadingTitle) return;
            var kb = Keyboard.current;
            bool advance = (kb != null && (kb.spaceKey.wasPressedThisFrame ||
                            kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) ||
                           Mouse.current?.leftButton.wasPressedThisFrame == true ||
                           Touchscreen.current?.primaryTouch.press.wasPressedThisFrame == true;
            Phase before = epilogue.Stage;
            float previousTime = epilogue.Elapsed;
            epilogue.Tick(Time.unscaledDeltaTime, advance);
            if (epilogue.Stage == Phase.Interlude && previousTime < TrueEndingSequence.StairsAt &&
                epilogue.Elapsed >= TrueEndingSequence.StairsAt)
                Sfx("stairs_up", volume: .8f);
            if (before == epilogue.Stage) return;
            if (epilogue.Stage == Phase.Fade)
                PlayDoorOpen();
            else if (epilogue.Stage == Phase.Blackout)
            {
                if (sound && impactClip) sound.PlayOneShot(impactClip, sfxVolume);
            }
            else if (epilogue.Stage == Phase.Return)
            {
                PartyProgress.FinishTrueEnding();
                loadingTitle = true;
                SceneManager.LoadSceneAsync("Title");
            }
        }

        static Texture2D BedroomShade()
        {
            const int width = 128, height = 52;
            var result = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Bedroom falloff", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float dx = (x - 67f) / 66f, dy = (y - 20f) / 39f;
                float alpha = Mathf.SmoothStep(0, .84f, (dx * dx + dy * dy) * .85f);
                result.SetPixel(x, y, new Color(.012f, .008f, .035f, alpha));
            }
            result.Apply(false, true);
            return result;
        }

        static void EpArt(Rect rect, Texture2D sheet, Rect uv, Color tint)
        {
            Color old = GUI.color;
            GUI.color = old * tint;
            GUI.DrawTextureWithTexCoords(rect, sheet, uv, true);
            GUI.color = old;
        }

        static readonly Color BedroomLight = new Color32(97, 99, 140, 255);

        static void EpActor(Sprite frame, float x, bool mirror, bool silhouette, bool speaking)
        {
            var sheet = frame.texture;
            Rect r = frame.rect;
            var uv = new Rect((mirror ? r.xMax : r.x) / sheet.width, r.y / sheet.height,
                (mirror ? -r.width : r.width) / sheet.width, r.height / sheet.height);
            Round(new Rect(x - 43, 365, 86, 13), new Color(0, 0, 0, .57f), 7);
            var at = new Rect(x - 96, 197, 192, 192);
            if (silhouette)
            {
                // A hairline of backlight on the lamp side keeps the silhouette legible.
                var rim = new Rect(at.x - 2, at.y - 1, at.width, at.height);
                EpArt(rim, sheet, uv, new Color(.44f, .47f, .62f, speaking ? .83f : .49f));
                EpArt(at, sheet, uv, Color.black);
            }
            else
                EpArt(at, sheet, uv, BedroomLight);
        }

        GUIStyle EpStyle(int fontSize, Color color, TextAnchor align)
        {
            return new GUIStyle(GUI.skin.label)
            {
                font = RoundFont, fontSize = fontSize, alignment = align, padding = new RectOffset(),
                wordWrap = true, richText = false, normal = { textColor = color }
            };
        }

        void DrawTrueEnding()
        {
            if (Event.current.type != EventType.Repaint) return;
            var oldMatrix = GUI.matrix;
            var oldColor = GUI.color;
            GUI.color = Color.white;
            GUI.matrix = Matrix4x4.identity;
            Phase stage = epilogue.Stage;
            if (stage != Phase.Discovery)
                Fill(new Rect(0, 0, Screen.width, Screen.height), Color.black);
            try
            {
                if (stage == Phase.Blackout || stage == Phase.Return ||
                    stage == Phase.Fade || stage == Phase.Interlude) return;
                float scale = Mathf.Min(Screen.width / 960f, Screen.height / 540f);
                GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 960 * scale) / 2,
                    (Screen.height - 540 * scale) / 2, 0), Quaternion.identity, new Vector3(scale, scale, 1));
                epName ??= EpStyle(18, Gold, TextAnchor.MiddleLeft);
                epText ??= EpStyle(22, Paper, TextAnchor.UpperLeft);
                epHint ??= EpStyle(13, new Color32(173, 169, 188, 255), TextAnchor.MiddleRight);

                bool discovery = stage == Phase.Discovery;
                bool silent = stage == Phase.Silence;
                bool dylan = epilogue.IsDylan;
                float elapsed = epilogue.Elapsed;
                if (epilogue.ShowBedroom)
                {
                    var room = new Rect(0, 16, 960, 384);
                    // Crop the intro's closed wardrobe and its rug out of the existing 2F sheet.
                    EpArt(room, bedroom, new Rect(298f/3840, 1f - 1144f/2160, 2400f/3840, 960f/2160),
                        BedroomLight);
                    bool talking = !silent && elapsed < Mathf.Clamp(epilogue.Text.Length / 14f, .56f, 2.35f);
                    int idle = silent ? 0 : (int)(elapsed * 5) % 8;
                    int mouth = (int)(elapsed * 7) % 8;
                    EpActor(dylan && talking ? dylanTalk[mouth] : dylanIdle[idle],
                        408, false, false, dylan);
                    GUI.DrawTexture(room, vignette, ScaleMode.StretchToFill, true);
                    EpActor(!dylan && talking ? samTalk[mouth] : samIdle[idle],
                        604, !dylan && talking, true, !dylan);
                }
                if (discovery || epilogue.ShowBedroom)
                    Fill(new Rect(0, 400, 960, 140), new Color32(14, 12, 22, 255));
                epName.normal.textColor = discovery ? Gold : dylan
                    ? new Color32(255, 172, 146, 255) : new Color32(158, 220, 238, 255);
                GUI.Label(new Rect(68, 411, 820, 27),
                    discovery ? PartyState.NameOf((PongPlayer)Speaker) : dylan ? "딜런" : "샘", epName);
                GUI.Label(new Rect(68, 445, 844, 66), discovery ? LastDialogue : epilogue.Text, epText);
                if (!silent)
                    GUI.Label(new Rect(600, 505, 292, 22), "Space    Enter    클릭", epHint);
                if (epilogue.SceneStart && elapsed < .36f)
                    Round(new Rect(0, 0, 960, 540), new Color(0, 0, 0, 1f - elapsed / .36f), 0);
            }
            finally
            {
                GUI.matrix = oldMatrix;
                GUI.color = oldColor;
            }
        }

        // A handle turns, the spring latch clears its strike and the door starts moving.
        static float[] MakeDoorOpen(int rate)
        {
            var samples = new float[(int)(rate * .46)];
            const double tau = 2 * System.Math.PI;
            double Filter(double hz) => 1 - System.Math.Exp(-tau * hz / rate);
            double a = Filter(155), b = Filter(690), c = Filter(2300), d = Filter(6400);
            double low = 0, wood = 0, mid = 0, high = 0, peak = .001;
            uint seed = 0xD83B51A6u;
            double Clack(double time, double pitch, double metal, double weight)
            {
                if (time < 0 || time > .19) return 0;
                double p = tau * pitch * time;
                double touch = .9 * (high - mid) + .58 * (mid - wood);
                double ring = .23 * System.Math.Sin(1411 * p) + .14 * System.Math.Sin(2337 * p)
                            + .084 * System.Math.Sin(3865 * p);
                double panel = .41 * System.Math.Sin(174 * p) + .25 * System.Math.Sin(297 * p)
                             + .17 * System.Math.Sin(513 * p) + 1.14 * (wood - low);
                return System.Math.Min(1, time * 3500)
                     * (metal * (touch * System.Math.Exp(-time * 256) + ring * System.Math.Exp(-time * 78))
                     + weight * panel * System.Math.Exp(-time * 43));
            }
            for (int i = 0; i < samples.Length; i++)
            {
                seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                high += d * (seed / 2147483648.0 - 1 - high);
                mid += c * (high - mid);
                wood += b * (mid - wood);
                low += a * (wood - low);
                double t = i / (double)rate;
                double v = Clack(t - .007, 1.08, .89, .41) + Clack(t - .026, 1.26, .53, .23)
                         + Clack(t - .123, .88, 1.02, .93) + Clack(t - .146, 1.12, .36, .21);
                double slide = (t - .077) / .043;
                v += (.302 * (mid - wood) + .101 * (high - mid)) * System.Math.Exp(-slide * slide);
                double move = (t - .204) / .081;
                v += (.313 * (wood - low) + .051 * (mid - wood)
                    + .018 * System.Math.Sin(tau * (249 + 81 * t) * t)) * System.Math.Exp(-move * move);
                samples[i] = (float)System.Math.Tanh(v);
                peak = System.Math.Max(peak, System.Math.Abs(samples[i]));
            }
            for (int i = 0; i < samples.Length; i++) samples[i] *= (float)(.33 / peak);
            samples[0] = samples[samples.Length - 1] = 0;
            return samples;
        }

        // Dry, close contact. A short fabric rush leads into the same low body impact.
        static float[] MakeImpact(int rate)
        {
            var samples = new float[(int)(.38 * rate)];
            const double tau = 2 * System.Math.PI;
            double Coeff(double hz) => 1 - System.Math.Exp(-tau * hz / rate);
            double a = Coeff(140), b = Coeff(610), c = Coeff(2280), d = Coeff(5400);
            double lo = 0, mid = 0, hi = 0, air = 0, peak = .001;
            uint seed = 0x21A6B14Du;
            for (int i = 0; i < samples.Length; ++i)
            {
                seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                double n = seed / 2147483648.0 - 1;
                air += d * (n - air);
                hi += c * (air - hi);
                mid += b * (hi - mid);
                lo += a * (mid - lo);

                double t = i / (double)rate - .027;
                double clothTime = (t - .009) / .026;
                double cloth = System.Math.Exp(-clothTime * clothTime);
                double v = cloth * (.38 * (hi - lo) + .05 * (air - hi));
                if (t >= 0)
                {
                    double drop = 1 - System.Math.Exp(-t * 106);
                    double body = .64 * System.Math.Sin(tau * (98 * t + 1.08 * drop))
                                + .36 * System.Math.Sin(tau * (174 * t + .96 * drop))
                                + .17 * System.Math.Sin(tau * (274 * t + 1.08 * drop));
                    double attack = 1 - System.Math.Exp(-t * 2300);
                    v += attack * (
                        (body + 2.72 * (mid - lo)) * System.Math.Exp(-t * 31)
                      + (1.55 * (hi - mid) + 1.56 * (air - hi)) * System.Math.Exp(-t * 88)
                      + .62 * (hi - mid) * System.Math.Exp(-t * 40)
                      + .61 * (mid - lo) * System.Math.Exp(-t * 15));
                }
                v = System.Math.Tanh(v) * System.Math.Min(1, (t + .027) * 170) * System.Math.Min(1, (.353 - t) * 55);
                samples[i] = (float)v;
                peak = System.Math.Max(peak, System.Math.Abs(v));
            }
            for (int i = 0; i < samples.Length; ++i) samples[i] *= (float)(.355 / peak);
            samples[0] = samples[samples.Length - 1] = 0;
            return samples;
        }



    }
}

using UnityEngine;

namespace HouseParty
{
    // The record and the cupboard rattle need separate sources so one never cuts off the other.
    [DisallowMultipleComponent]
    public sealed class UpstairsRecord : MonoBehaviour
    {
        PartySimulationManager game;
        PlayerFloorSwitcher player;
        AudioSource source;
        AudioClip loop;
        bool paused, generated;

        void Awake()
        {
            game = GetComponent<PartySimulationManager>();
            player = FindAnyObjectByType<PlayerFloorSwitcher>();
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
        }

        void LateUpdate()
        {
            if (game.State == null || game.State.Ended || !game.State.Active(Signal.RecordPlaying))
            {
                if (source.isPlaying || paused) source.Stop();
                paused = false;
                return;
            }

            if (game.Paused)
            {
                if (source.isPlaying) { source.Pause(); paused = true; }
                return;
            }
            if (paused) { source.UnPause(); paused = false; }
            if (!source.isPlaying)
            {
                if (!loop)
                {
                    // Window Seat from Resources. The old synthesised loop is the fallback.
                    loop = Resources.Load<AudioClip>("Party/Music/WindowSeat");
                    if (!loop) { loop = MakeLoop(); generated = true; }
                }
                source.clip = loop;
                source.volume = 0;
                // The needle drops first (PartySound), then the music comes in.
                source.PlayDelayed(.38f);
            }
            float volume = player && player.CurrentFloor == 2 ? .48f :
                game.State.Active(Signal.UpstairsMusic) ? .14f : 0;
            source.volume = Mathf.MoveTowards(source.volume, volume, Time.deltaTime * 2);
        }

        // Four bars of muted electric piano. Wrap note tails so the loop has no hard cut.
        static AudioClip MakeLoop()
        {
            const int rate = 22050, beat = rate / 2;
            var samples = new float[16 * beat];
            void Note(int tick, int pitch, float gain)
            {
                float hz = 440 * Mathf.Pow(2, (pitch - 69) / 12f);
                for (int i = 0; i < 3 * beat; i++)
                {
                    float t = (float)i / rate, phase = 2 * Mathf.PI * hz * t;
                    float env = Mathf.Min(1, t * 80) * Mathf.Exp(-3.7f * t) * Mathf.Min(1, (1.5f - t) * 20);
                    samples[(tick * beat + i) % samples.Length] += gain * env *
                        (Mathf.Sin(phase) + .18f * Mathf.Sin(2 * phase));
                }
            }
            int[] bass = { 41, 40, 38, 43 };
            int[] keys = { 60, 64, 69, 67, 59, 62, 67, 64, 57, 60, 65, 64, 59, 62, 69, 67 };
            for (int i = 0; i < keys.Length; i++)
            {
                if (i % 4 == 0) Note(i, bass[i / 4], .24f);
                Note(i, keys[i], .19f);
            }
            var clip = AudioClip.Create("Bedroom record", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void OnDestroy()
        {
            if (loop && generated) Destroy(loop);
            if (source) Destroy(source);
        }
    }
}

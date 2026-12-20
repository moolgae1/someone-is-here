using System.Collections.Generic;
using UnityEngine;

namespace HouseParty
{
    // Sound effects from Resources/Party/Sfx, played where the game logic reports the event.
    // A sound from the other floor is played quietly. Replace a file to change its sound.
    public sealed partial class PartySimulationManager
    {
        [Header("Sound effects")]
        [SerializeField, UnityEngine.Range(0f, 1f)] float sfxVolume = .8f;
        [SerializeField, UnityEngine.Range(0f, 1f)] float otherFloorVolume = .22f;

        readonly Dictionary<string, AudioClip> sfx = new();
        // wardrobe_shake.wav is 0.27 s. The closet knocks twice with a short breath between.
        const float ShakeLength = .27f, ShakeGap = .36f;
        bool shakeAgain;
        float pongTimer;
        int pongHits;

        /// <summary>Plays one effect. floor 0 means it is not tied to a place (UI).</summary>
        bool Sfx(string name, int floor = 0, float volume = 1f)
        {
            if (!sound) return false;
            if (!sfx.TryGetValue(name, out var clip))
                sfx[name] = clip = Resources.Load<AudioClip>("Party/Sfx/" + name);
            if (!clip) return false;
            if (floor != 0 && floor != Floor) volume *= otherFloorVolume;
            sound.PlayOneShot(clip, volume * sfxVolume);
            return true;
        }

        // The table during a match: bounces, and now and then a ball landing in a cup.
        void UpdateSound()
        {
            if (State == null || !State.Round || Paused || State.Ended) return;
            pongTimer -= Time.deltaTime * Mathf.Max(.5f, Speed);
            if (pongTimer > 0) return;
            pongTimer = Random.Range(.7f, 1.6f);
            if (++pongHits % 6 == 0) Sfx("beerpong_plop", 1, .7f);
            else Sfx("pingpong_hit_0" + Random.Range(1, 4), 1, .45f);
        }
    }
}

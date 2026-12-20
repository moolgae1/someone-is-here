using UnityEngine;

namespace HouseParty
{
    // Background music follows the living-room speaker (O02, O03).
    //   8-bit track : the party's normal song, looping.
    //   Disco track : plays from its start while a fast song is on, then the 8-bit track returns.
    //   Upstairs    : the same music through the floor, low-passed and quieter.
    //   Speaker off : silence, so the bedroom record can be heard.
    // Clips live in Resources/Party/Music. Replace the files to change the songs.
    public sealed partial class PartySimulationManager
    {
        [Header("Music")]
        [SerializeField, UnityEngine.Range(0f, 1f)] float musicVolume = .5f;
        [SerializeField, UnityEngine.Range(0f, 1f)] float upstairsVolume = .55f;
        [Tooltip("2층에서 들리는 소리의 고음 차단 주파수(Hz). 낮을수록 먹먹하다")]
        [SerializeField, Min(100f)] float upstairsCutoff = 650f;
        [SerializeField, Min(.1f)] float musicFadeSeconds = .8f;
        [Tooltip("신나는 곡이 최소한 이만큼은 들린다 (초). 게임 속 3분은 6초뿐이라 소리만 더 길게 튼다")]
        [SerializeField, Min(0f)] float fastSongSeconds = 10f;
        [Tooltip("신나는 곡이 끝날 때 잦아드는 시간 (초)")]
        [SerializeField, Min(.1f)] float fastSongFadeOut = 3f;
        float fastHeld;

        const float OpenCutoff = 22000f;
        AudioSource partySong, fastSong;
        AudioLowPassFilter partyMuffle, fastMuffle;
        bool musicReady, wasFast;
        float musicLevel, fastMix, muffle;

        AudioSource MusicChannel(string title, string clip, out AudioLowPassFilter filter)
        {
            var child = new GameObject(title);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.clip = Resources.Load<AudioClip>(clip);
            source.loop = true;
            source.playOnAwake = false;
            source.volume = 0;
            filter = child.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = OpenCutoff;
            return source;
        }

        void UpdateMusic()
        {
            if (!musicReady)
            {
                musicReady = true;
                partySong = MusicChannel("Party song", "Party/Music/JingleBells_8bit", out partyMuffle);
                fastSong = MusicChannel("Fast song", "Party/Music/JingleBells_Disco", out fastMuffle);
                if (partySong.clip) partySong.Play();
                // The scene opens upstairs, so start muffled instead of sweeping down.
                muffle = Floor == 2 ? 1 : 0;
            }
            if (State == null) return;
            float step = Time.unscaledDeltaTime / musicFadeSeconds;
            bool on = !State.SpeakerOff && !loadingTitle && cine != Cine.TrueEnding;
            bool started = on && State.Active(Signal.FastSong) && fastSong.clip;
            if (started && !wasFast)
            {
                fastSong.time = 0;
                fastSong.Play();
                fastHeld = fastSongSeconds;
            }
            wasFast = started;
            // Keep the track going for its minimum length even after the game's fast song is over.
            if (fastHeld > 0 && !Paused) fastHeld -= Time.unscaledDeltaTime;
            bool fast = on && fastSong.clip && (started || fastHeld > 0);

            // Quieter while a card, the menu or a cinematic holds the game.
            float level = !on ? 0 : InCinematic ? .45f : Paused ? .7f : 1;
            musicLevel = Mathf.MoveTowards(musicLevel, level, step);
            fastMix = Mathf.MoveTowards(fastMix, fast ? 1 : 0, fast ? step : Time.unscaledDeltaTime / fastSongFadeOut);
            muffle = Mathf.MoveTowards(muffle, Floor == 2 ? 1 : 0, step * 1.5f);

            float volume = musicVolume * musicLevel * Mathf.Lerp(1, upstairsVolume, muffle);
            partySong.volume = volume * (1 - fastMix);
            fastSong.volume = volume * fastMix;
            if (fastMix <= 0 && fastSong.isPlaying) fastSong.Stop();
            // Sweep the cutoff on a log scale so the change sounds even.
            float cutoff = OpenCutoff * Mathf.Pow(upstairsCutoff / OpenCutoff, muffle);
            partyMuffle.cutoffFrequency = fastMuffle.cutoffFrequency = cutoff;
        }
    }
}

using System;
using System.Media;
using System.Threading.Tasks;

namespace ConwaysGameOfLife.Sound
{
    public enum Track { None, Theme, PrimordialSoup };

    public static class SoundManager
    {
        private static readonly Lazy<SoundPlayer> s_theme = new Lazy<SoundPlayer>(() => new SoundPlayer(Resource.Theme));
        private static readonly Lazy<SoundPlayer> s_primordialSoup = new Lazy<SoundPlayer>(() => new SoundPlayer(PrimordialSoup.CreateWave()));
        private static Track s_playing = Track.None;

        /// <summary>
        /// Loop a track in place of the last one. A track that is already playing carries on without a break.
        /// </summary>
        public static void Play(Track track)
        {
            if (track == s_playing)
            {
                return;
            }

            GetPlayer(s_playing)?.Stop();
            GetPlayer(track)?.PlayLooping();
            s_playing = track;
        }

        /// <summary>
        /// Play thunder once, on top of the track.
        /// </summary>
        public static void PlayThunder()
        {
            Task.Run(() =>
            {
                var (left, right) = Thunder.CreateSamples();
                SoundEffect.Play(left, 1, 0);
                SoundEffect.Play(right, 1, 1);
            });
        }

        public static void StopEffects()
        {
            SoundEffect.StopAll();
        }

        private static SoundPlayer GetPlayer(Track track)
        {
            switch (track)
            {
                case Track.Theme:
                    return s_theme.Value;
                case Track.PrimordialSoup:
                    return s_primordialSoup.Value;
                default:
                    return null;
            }
        }
    }
}
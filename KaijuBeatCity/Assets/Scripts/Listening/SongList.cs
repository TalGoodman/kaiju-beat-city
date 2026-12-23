using System;
using UnityEngine;

namespace KaijuBeatCity.Listening
{
    /// <summary>The songs that ship with the game.</summary>
    [CreateAssetMenu(menuName = "Kaiju Beat City/Song list")]
    public sealed class SongList : ScriptableObject
    {
        [Serializable]
        public sealed class Song
        {
            public string Title, Artist, Licence;
            public AudioClip Clip;
        }

        public Song[] Songs = Array.Empty<Song>();
    }
}

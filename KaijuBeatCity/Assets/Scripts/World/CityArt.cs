using System;
using UnityEngine;

namespace KaijuBeatCity.Game
{
    /// <summary>Every model the city is made of. ArtBuilder fills it in after the models are exported.</summary>
    public sealed class CityArt : ScriptableObject
    {
        /// <summary>A mesh with the materials it needs.</summary>
        [Serializable]
        public struct Shape
        {
            public Mesh Mesh;
            public Material[] Materials;

            public void Show(MeshFilter filter, MeshRenderer renderer)
            {
                filter.sharedMesh = Mesh;
                renderer.sharedMaterials = Materials;
            }
        }

        /// <summary>A shape at falling levels of detail, close to far.</summary>
        [Serializable]
        public class Model
        {
            public string Name;
            public Shape[] Levels;
        }

        /// <summary>Something that can be smashed, with the pieces it breaks into.</summary>
        [Serializable]
        public sealed class Block : Model
        {
            /// <summary>Chance to be used when it is picked. Lower for buildings that only differ in their sign.</summary>
            public float Share = 1f;
            public float HalfWidth, HalfDepth, Height;
            public Shape[] Pieces;
            public Vector3[] PieceCenters;
        }

        public Block[] Houses, MidRises, Towers, Billboards;
        public Model[] Streets, Lots;
        public Shape[] Chunks;
        public Shape Skyline;
    }
}

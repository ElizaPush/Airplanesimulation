using System;
using System.Collections.Generic;
using UnityEngine;

namespace JamzeySt.Strew
{
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class StrewStamp : MonoBehaviour
    {
        [Serializable]
        public sealed class Piece
        {
            public Transform Target;
            public float Lift;
            public Vector3 Normal = Vector3.up;
        }

        public List<Piece> Pieces = new List<Piece>();
        [Min(0f)] public float Radius = 1f;
        [Min(0f)] public float Height = 1f;

        [Tooltip("Each piece settles onto the ground under it, keeping the height it had when the stamp was made.")]
        public bool Conform = true;
        [Tooltip("Pieces tilt with the slope under them.")]
        public bool Tilt;
        [Tooltip("Copies stay linked to this stamp, so editing the stamp updates them. Drop-out needs this off.")]
        public bool KeepLinked;
        [Range(0f, 0.9f), Tooltip("Chance that a piece is left out of a copy.")]
        public float DropOut;
        [Range(0f, 180f), Tooltip("Random turn per piece, in degrees either way.")]
        public float PieceTurn;
        [Range(0f, 0.9f), Tooltip("Random size change per piece, either way.")]
        public float PieceScale;

        [HideInInspector] public GameObject Source;

        public int LivePieces
        {
            get
            {
                int n = 0;
                foreach (var p in Pieces)
                    if (p != null && p.Target != null) n++;
                return n;
            }
        }
    }
}

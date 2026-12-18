using System;
using UnityEngine;

namespace Octo.Robot
{
    /// <summary>
    /// One drawn part of a robot, as a punch sees it: the space the part fills, in the space of the bone it moves with.
    /// The shape is the part's hull cut by 26 flat sides (see <see cref="OctoRobotHull"/>): a box with its edges and
    /// corners bevelled off, close to the blocky parts these robots are made of. Measured by Tools > Octopus Robot >
    /// Measure Punch Shapes, since the meshes cannot be read in a build.
    /// </summary>
    [Serializable]
    public struct OctoRobotBodyPart
    {
        #region [ ===== Fields ===== ]

        /// <summary>The bone the part moves with. Fingers count as the hand, the jaw and eyes as the head.</summary>
        public HumanBodyBones bone;

        /// <summary>A ball round the whole part, in the bone's space: anything outside it is nowhere near the part.</summary>
        public Vector3 centre;
        public float radius;

        /// <summary>How far the part reaches along each of the hull's 13 directions, both ways, in the bone's space.</summary>
        public float[] lows;
        public float[] highs;

        #endregion
    }

    /// <summary>
    /// A robot's fist, as a punch uses it: the outermost corners of the drawn hand, in the hand bone's space. A punch
    /// lands where one of them meets a drawn part of another robot.
    /// </summary>
    [Serializable]
    public struct OctoRobotFistShape
    {
        #region [ ===== Fields ===== ]

        /// <summary>The left or the right hand.</summary>
        public HumanBodyBones bone;

        /// <summary>The corners of the fist, in the hand bone's space.</summary>
        public Vector3[] points;

        /// <summary>The middle of the fist, in the hand bone's space.</summary>
        public Vector3 centre;

        #endregion
    }

    /// <summary>
    /// The 26-sided hull a robot's drawn parts are measured as: two sides across each of 13 directions, the three
    /// axes, the six diagonals of the faces and the four of the box. Telling whether a point is inside one takes 13
    /// dot products.
    /// </summary>
    public static class OctoRobotHull
    {
        #region [ ===== Constants ===== ]

        public const int AxisCount = 13;

        private const float Edge = 0.70710678f;
        private const float Corner = 0.57735027f;

        /// <summary>The 13 directions, each of length 1.</summary>
        public static readonly Vector3[] Axes =
        {
            new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f), new Vector3(0f, 0f, 1f),
            new Vector3(Edge, Edge, 0f), new Vector3(Edge, -Edge, 0f), new Vector3(Edge, 0f, Edge),
            new Vector3(Edge, 0f, -Edge), new Vector3(0f, Edge, Edge), new Vector3(0f, Edge, -Edge),
            new Vector3(Corner, Corner, Corner), new Vector3(Corner, Corner, -Corner),
            new Vector3(Corner, -Corner, Corner), new Vector3(Corner, -Corner, -Corner),
        };

        #endregion

        #region [ ===== Public API ===== ]

        /// <summary>
        /// How far <paramref name="__point"/> is outside the part, in the part's bone's space: below 0 inside, by
        /// as much as it is in from the nearest side. Outside, the distance to the side it is furthest past, which
        /// is the true distance off a face and a little less than it off an edge or a corner. Also the way out of
        /// the part through that side, and how far, for a point inside.
        /// </summary>
        public static float Outside(in OctoRobotBodyPart __part, Vector3 __point, out Vector3 __wayOut, out float __depth)
        {
            float __outside = float.NegativeInfinity;
            __depth = float.PositiveInfinity;
            __wayOut = Vector3.up;

            float[] __lows = __part.lows;
            float[] __highs = __part.highs;

            for (int __k = 0; __k < AxisCount; __k++)
            {
                Vector3 __axis = Axes[__k];
                float __along = __axis.x * __point.x + __axis.y * __point.y + __axis.z * __point.z;

                float __pastLow = __lows[__k] - __along;
                float __pastHigh = __along - __highs[__k];
                if (__pastLow > __outside) __outside = __pastLow;
                if (__pastHigh > __outside) __outside = __pastHigh;

                // The nearest way out, for a point inside: through the side it is least far in from.
                if (-__pastLow < __depth)
                {
                    __depth = -__pastLow;
                    __wayOut = -__axis;
                }

                if (-__pastHigh < __depth)
                {
                    __depth = -__pastHigh;
                    __wayOut = __axis;
                }
            }

            return __outside;
        }

        /// <summary>Whether the part's measurements are whole: a part measured by an older tool, or not at all, is not.</summary>
        public static bool IsValid(in OctoRobotBodyPart __part)
        {
            return __part.lows != null && __part.highs != null &&
                   __part.lows.Length == AxisCount && __part.highs.Length == AxisCount;
        }

        #endregion
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>A junction of two roads: column (west to east) and row (north to south).</summary>
    public readonly struct RoadNode
    {
        public readonly int X;
        public readonly int Row;

        public RoadNode(int x, int row)
        {
            X = x;
            Row = row;
        }

        public bool Same(in RoadNode other) => X == other.X && Row == other.Row;
    }

    /// <summary>The right-hand driving line between two neighbouring junctions.</summary>
    public struct Lane
    {
        public float DirX, DirZ;
        public float X0, Z0, X1, Z1;

        public float Heading => Mathf.Atan2(DirX, DirZ);
        public float Length => (X1 - X0) * DirX + (Z1 - Z0) * DirZ;
        public float Progress(float x, float z) => (x - X0) * DirX + (z - Z0) * DirZ;
        public bool SameDirection(in Lane other) => DirX == other.DirX && DirZ == other.DirZ;
    }

    /// <summary>A spot on the pavement loop around a block.</summary>
    public struct RingPoint
    {
        public Vector3 Pos;
        public float Yaw;
    }

    /// <summary>A kerbside parking place.</summary>
    public sealed class ParkingSlot
    {
        public int Index;
        public Vector3 Pos;
        public float Yaw;
        public float ReservedUntil;
    }

    /// <summary>A named spot of the story: where to stand and where the building front is.</summary>
    public struct Place
    {
        public Vector3 Pos;
        public float FrontZ;
    }

    /// <summary>
    /// The street grid of Karaliman in Unity axes: x east, z NORTH, metres, origin in the middle of town.
    /// Rows count from the north as in the original, so row 4 is the harbour side.
    /// </summary>
    public static class CityLayout
    {
        public const float Pitch = 71.2f;      // block + pavements + road
        public const float Block = 51.2f;
        public const float Sidewalk = 4f;
        public const float Road = 12f;
        public const int Columns = 6;
        public const int Rows = 5;
        public const float SidewalkHeight = .15f;
        public const float LaneOffset = 2.35f;

        public const float EdgeX = Columns * .5f * Pitch + Road * .5f + Sidewalk;
        public const float NorthEdge = Rows * .5f * Pitch + Road * .5f + Sidewalk;
        public const float QuayEdge = -(Rows * .5f * Pitch + Road * .5f + 15f);

        const float RingHalf = Block * .5f + 2.1f;
        public const float RingLength = RingHalf * 8f;

        public static float BlockX(int column) => (column - (Columns - 1) * .5f) * Pitch;
        public static float BlockZ(int row) => ((Rows - 1) * .5f - row) * Pitch;
        public static float RoadX(int column) => (column - Columns * .5f) * Pitch;
        public static float RoadZ(int row) => (Rows * .5f - row) * Pitch;

        /// <summary>Pavement height at a point; the kerbs are short ramps.</summary>
        public static float Ground(float x, float z)
        {
            float southRoadEdge = RoadZ(Rows) - Road * .5f;
            if (z < southRoadEdge) return SidewalkHeight * MathX.SStep(0f, .25f, southRoadEdge - z);
            if (Mathf.Abs(x) > RoadX(Columns) + Road * .5f || z > RoadZ(0) + Road * .5f) return SidewalkHeight;
            float u = Mathf.Abs(Mathf.Repeat(x + Columns * .5f * Pitch, Pitch) - Pitch * .5f);
            float v = Mathf.Abs(Mathf.Repeat(z + Rows * .5f * Pitch, Pitch) - Pitch * .5f);
            const float half = Block * .5f + Sidewalk;
            return SidewalkHeight * MathX.SStep(0f, .25f, Mathf.Min(half - u, half - v));
        }

        public static bool OnRoad(float x, float z) => Ground(x, z) < .05f;

        public static RoadNode NearestNode(float x, float z) => new RoadNode(
            Mathf.Clamp(MathX.Round(x / Pitch + Columns * .5f), 0, Columns),
            Mathf.Clamp(MathX.Round(-z / Pitch + Rows * .5f), 0, Rows));

        /// <summary>Junctions that can be reached from here. Fills the list to avoid allocations.</summary>
        public static void Neighbours(in RoadNode node, List<RoadNode> result)
        {
            result.Clear();
            if (node.X + 1 <= Columns) result.Add(new RoadNode(node.X + 1, node.Row));
            if (node.X - 1 >= 0) result.Add(new RoadNode(node.X - 1, node.Row));
            if (node.Row + 1 <= Rows) result.Add(new RoadNode(node.X, node.Row + 1));
            if (node.Row - 1 >= 0) result.Add(new RoadNode(node.X, node.Row - 1));
        }

        public static Vector3 NodePosition(in RoadNode node) => new Vector3(RoadX(node.X), 0f, RoadZ(node.Row));

        /// <summary>Right-hand traffic: the lane lies to the right of the driving direction.</summary>
        public static Lane LaneBetween(in RoadNode from, in RoadNode to, float offset = LaneOffset)
        {
            float fx = System.Math.Sign(to.X - from.X);
            float fz = -System.Math.Sign(to.Row - from.Row);
            float ox = fz * offset, oz = -fx * offset;
            return new Lane
            {
                DirX = fx,
                DirZ = fz,
                X0 = RoadX(from.X) + fx * 7f + ox,
                Z0 = RoadZ(from.Row) + fz * 7f + oz,
                X1 = RoadX(to.X) - fx * 7f + ox,
                Z1 = RoadZ(to.Row) - fz * 7f + oz
            };
        }

        /// <summary>Point at arc length s on the pavement loop of a block, walking clockwise seen from above.</summary>
        public static RingPoint Ring(int column, int row, float s)
        {
            const float side = RingHalf * 2f;
            s = Mathf.Repeat(s, side * 4f);
            int k = Mathf.Min((int)(s / side), 3);
            float u = s - k * side - RingHalf;
            float cx = BlockX(column), cz = BlockZ(row);
            switch (k)
            {
                case 0: return new RingPoint { Pos = new Vector3(cx + u, 0f, cz + RingHalf), Yaw = MathX.HalfPi };
                case 1: return new RingPoint { Pos = new Vector3(cx + RingHalf, 0f, cz - u), Yaw = MathX.Pi };
                case 2: return new RingPoint { Pos = new Vector3(cx - u, 0f, cz - RingHalf), Yaw = -MathX.HalfPi };
                default: return new RingPoint { Pos = new Vector3(cx - RingHalf, 0f, cz + u), Yaw = 0f };
            }
        }

        /// <summary>The fixed parking places along the kerbs.</summary>
        public static List<ParkingSlot> BuildParkingSlots()
        {
            var slots = new List<ParkingSlot>();
            const float kerb = Block * .5f + Sidewalk + 1.05f;
            for (int i = 0; i < Columns; i++)
            for (int j = 0; j < Rows; j++)
            for (int k = 0; k < 3; k++)
            {
                int side = (i * 7 + j * 13 + k * 5) % 4;
                float along = -16f + (i * 11 + j * 5 + k * 17) % 9 * 4f;
                if (i == 2 && j == 2 && side == 2) continue; // keep the club front free
                float cx = BlockX(i), cz = BlockZ(j);
                var slot = new ParkingSlot { Index = slots.Count };
                switch (side)
                {
                    case 0: slot.Pos = new Vector3(cx + along, 0f, cz + kerb); slot.Yaw = MathX.HalfPi; break;
                    case 1: slot.Pos = new Vector3(cx + kerb, 0f, cz - along); slot.Yaw = 0f; break;
                    case 2: slot.Pos = new Vector3(cx + along, 0f, cz - kerb); slot.Yaw = -MathX.HalfPi; break;
                    default: slot.Pos = new Vector3(cx - kerb, 0f, cz - along); slot.Yaw = MathX.Pi; break;
                }
                slots.Add(slot);
            }
            return slots;
        }
    }
}

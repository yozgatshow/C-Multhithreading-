using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>A street light: position of the bulb and its relative strength.</summary>
    public struct StreetLamp
    {
        public Vector3 Pos;
        public float Strength;
    }

    /// <summary>The spots the story and the shops use.</summary>
    public sealed class Places
    {
        public Place Club, Hotel, Park, Yard, Dock, Gunsmith, Restaurant, Garage;
    }

    /// <summary>The finished town: geometry in the scene plus everything the game logic asks about.</summary>
    public sealed class City
    {
        public readonly CollisionWorld Collision = new CollisionWorld();
        public readonly PropField Props = new PropField();
        public readonly Places Places = new Places();
        public readonly List<StreetLamp> Lamps = new List<StreetLamp>();
        public readonly Transform Root;

        public City(Transform parent)
        {
            Root = new GameObject("Karaliman").transform;
            Root.SetParent(parent, false);
        }
    }
}

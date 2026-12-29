using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The way through a wall of a corridor in the hospital: with a door, or open.</summary>
    public struct HospitalWay
    {
        public int floor;
        public float x;

        /// <summary>In the wall on the side of the street, else in the one at the back.</summary>
        public bool front;
        public float width;
        public bool open;
        public DoorKind kind;
        public string sign;
    }

    /// <summary>Every way out of the corridors of the hospital. Walls, doors, signs and rails are all made from this one list. Any thread.</summary>
    public static class HospitalPlan
    {
        public const float DoorHigh = 2.1f;
        private const float Single = 1.3f;
        private const float Double = 1.7f;

        public static readonly HospitalWay[] Ways =
        {
            Door(0, -18.4f, true, Single, DoorKind.Inner, "Gipskamer"), Open(0, -5.2f, true, 1.9f, null), Open(0, 5.2f, true, 1.9f, null),
            Door(0, 11.2f, true, Double, DoorKind.Inner, "Spoedeisende hulp"), Door(0, 18.4f, true, Double, DoorKind.Inner, "Spoedeisende hulp"),
            Door(0, -17.6f, false, Single, DoorKind.Inner, "R\u00F6ntgen"), Door(0, -8.2f, false, Single, DoorKind.Inner, "Scan"),
            Door(0, 9.4f, false, Single, DoorKind.Staff, "Personeel"), Door(0, 17.5f, false, Single, DoorKind.Staff, "Magazijn"),

            Door(1, -14.8f, true, Double, DoorKind.Inner, "Intensive care"), Open(1, 0f, true, 3.0f, "Familiekamer"), Door(1, 14.8f, true, Double, DoorKind.Inner, "Uitslaapkamer"),
            Door(1, -17.0f, false, Single, DoorKind.Staff, "Laboratorium"), Door(1, -7.7f, false, Single, DoorKind.Staff, "Sterilisatie"),
            Door(1, 9.9f, false, Double, DoorKind.Staff, "Operatiekamer 1"), Door(1, 18f, false, Double, DoorKind.Staff, "Operatiekamer 2"),

            Door(2, -18.4f, true, Single, DoorKind.Inner, "Kamer 201"), Door(2, -11.2f, true, Single, DoorKind.Inner, "Kamer 202"), Door(2, -3.8f, true, Single, DoorKind.Inner, "Kamer 203"),
            Open(2, 3.8f, true, 4.6f, null), Door(2, 11.2f, true, Single, DoorKind.Staff, "Personeelskamer"), Door(2, 18.4f, true, Single, DoorKind.Staff, "Directie"),
            Door(2, -17.0f, false, Single, DoorKind.Inner, "Fysiotherapie"), Open(2, -7.7f, false, 1.9f, "Dagkamer"),
            Door(2, 9.9f, false, Single, DoorKind.Staff, "Vergaderzaal"), Door(2, 18f, false, Single, DoorKind.Staff, "Artsenkamer"),

            // The same on every floor: the way to the stairs, and the lifts.
            Open(0, -1.45f, false, 3.2f, null), Lift(0, 0), Lift(0, 1), Open(1, -1.45f, false, 3.2f, null), Lift(1, 0), Lift(1, 1),
            Open(2, -1.45f, false, 3.2f, null), Lift(2, 0), Lift(2, 1)
        };

        private static HospitalWay Door(int floor, float x, bool front, float width, DoorKind kind, string sign)
        {
            return new HospitalWay { floor = floor, x = x, front = front, width = width, kind = kind, sign = sign };
        }

        private static HospitalWay Open(int floor, float x, bool front, float width, string sign)
        {
            return new HospitalWay { floor = floor, x = x, front = front, width = width, open = true, sign = sign };
        }

        private static HospitalWay Lift(int floor, int lift)
        {
            return new HospitalWay { floor = floor, x = HospitalPlaces.LiftX(lift), width = 1.4f, kind = DoorKind.Lift };
        }

        public static void Doors(IslandBuilding b, List<DoorSpec> list)
        {
            for (int i = 0; i < Ways.Length; i++)
            {
                HospitalWay w = Ways[i];
                if (w.open)
                {
                    continue;
                }
                DoorSpec door = InteriorPlans.Inner(b, new Vector3(w.x, w.floor * HospitalPlaces.FloorHigh, w.front ? HospitalPlaces.HallZ : HospitalPlaces.BackZ), w.front ? 180f : 0f, w.width, w.kind);
                door.part = w.floor;
                door.twoLeaves = w.width > 1.35f;
                door.cell = w.kind == DoorKind.Lift ? LiftAt(w.x) + 1 : 0;
                list.Add(door);
            }
        }

        private static int LiftAt(float x)
        {
            return Mathf.Abs(x - HospitalPlaces.LiftX(0)) < 0.1f ? 0 : 1;
        }

        /// <summary>The ways through one wall, from left to right.</summary>
        public static List<HospitalWay> Along(int floor, bool front)
        {
            List<HospitalWay> list = new List<HospitalWay>();
            for (int i = 0; i < Ways.Length; i++)
            {
                if (Ways[i].floor == floor && Ways[i].front == front)
                {
                    list.Add(Ways[i]);
                }
            }
            list.Sort((a, c) => a.x.CompareTo(c.x));
            return list;
        }
    }
}

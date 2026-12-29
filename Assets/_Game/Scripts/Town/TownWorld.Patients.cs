using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>
    /// The ambulance of the town for a player on the ground, when nobody plays a doctor, and the people of the town that doctors look after. What it means
    /// for somebody's body is in MedicalWorld; this is only what there is to see.
    /// </summary>
    public sealed partial class TownWorld
    {
        private sealed class AmbulanceRun
        {
            public ulong client;
            public Vector3 at;
            public TownAgent car;
            public TownAgent medic;
            public double nextTry;
            public double kneltAt;
            public bool ready;
        }

        private readonly List<AmbulanceRun> runs = new List<AmbulanceRun>();

        /// <summary>Sends an ambulance to a player. False when the town stands still.</summary>
        public bool SendAmbulance(ulong client, Vector3 at)
        {
            EndAmbulance(client);
            runs.Add(new AmbulanceRun { client = client, at = at });
            return true;
        }

        /// <summary>The medic is done on the spot: now they can be taken along.</summary>
        public bool AmbulanceReady(ulong client)
        {
            AmbulanceRun run = runs.Find(r => r.client == client);
            return run != null && run.ready;
        }

        public void EndAmbulance(ulong client)
        {
            for (int i = runs.Count - 1; i >= 0; i--)
            {
                if (runs[i].client != client)
                {
                    continue;
                }
                if (runs[i].medic != null)
                {
                    Remove(runs[i].medic);
                }
                if (runs[i].car != null && !runs[i].car.gone)
                {
                    Wander(runs[i].car);
                }
                runs.RemoveAt(i);
            }
        }

        private void Ambulances(double now)
        {
            for (int i = 0; i < runs.Count; i++)
            {
                AmbulanceRun run = runs[i];
                Vector3? at = life.Where(run.client);
                run.at = at ?? run.at;
                if (run.car == null || run.car.gone)
                {
                    if (now > run.nextTry)
                    {
                        run.nextTry = now + 1.5d;
                        run.car = Appear(TownKind.Ambulance, run.at, 90f, 260f);
                        if (run.car != null)
                        {
                            SendTo(run.car, run.at, true);
                        }
                    }
                    continue;
                }
                if (run.medic == null || run.medic.gone)
                {
                    bool close = Flat(run.car.now.at, run.at) < HelpMetres * HelpMetres && run.car.drive.speed < 1f;
                    if (run.car.drive.arrived || close)
                    {
                        run.car.drive.arrived = true;
                        run.medic = StepOut(run.car, TownKind.Medic);
                    }
                    continue;
                }
                WalkBrain m = run.medic.walk;
                m.goal = run.at + (run.car.now.at - run.at).normalized * 0.75f;
                m.faceYaw = Yaw(run.at - run.medic.now.at);
                run.medic.now.pose = m.there ? TownPose.Kneel : TownPose.Free;
                run.kneltAt = m.there && run.kneltAt == 0d ? now : run.kneltAt;
                run.ready |= run.kneltAt > 0d && now - run.kneltAt > Mathf.Min(5f, Rules.ambulance_seconds);
            }
        }

        // ---------------------------------------------------------------- hurt people of the town, for doctors

        /// <summary>Somebody lies on the pavement, some distance from a place. False when there is none.</summary>
        public bool LieInStreet(Vector3 near, float from, float to, out TownAgent made)
        {
            made = null;
            if (!ready)
            {
                return false;
            }
            for (int tries = 0; tries < 60; tries++)
            {
                int place = random.Next(walks.places.Count);
                Vector3 at = walks.places[place];
                float far = Flat(at, near);
                if (walks.links[place].Count == 0 || far < from * from || far > to * to || !Hidden(at, true))
                {
                    continue;
                }
                made = AddPerson(TownKind.Person, at, place);
                if (made == null)
                {
                    return false;
                }
                made.walk.state = WalkState.Down;
                made.walk.slide = Vector3.zero;
                made.now.pose = TownPose.Down;
                made.busy = true;
                return true;
            }
            return false;
        }

        /// <summary>Somebody in a hospital bed. Null while the town is not awake: then the bed only looks empty.</summary>
        public TownAgent LieInBed(Vector3 at, float yaw)
        {
            TownAgent a = ready ? AddPerson(TownKind.Person, at, -1) : null;
            if (a != null)
            {
                a.walk.state = WalkState.Bed;
                a.now.pose = TownPose.Bed;
                a.now.yaw = yaw;
                a.busy = true;
            }
            return a;
        }

        /// <summary>Treated in the street: on their feet again and on their way.</summary>
        public void StandUp(TownAgent a)
        {
            if (a != null && !a.gone)
            {
                GetUp(a);
            }
        }

        /// <summary>Into an ambulance, or anywhere else out of sight.</summary>
        public void TakeAway(TownAgent a)
        {
            if (a != null)
            {
                Remove(a);
            }
        }

        /// <summary>Not a patient any more: somebody in the street walks on, somebody in a bed goes home.</summary>
        public void LetGo(TownAgent a)
        {
            if (a == null || a.gone)
            {
                return;
            }
            if (a.walk != null && a.walk.state == WalkState.Bed)
            {
                Remove(a);
            }
            else if (a.now.pose == TownPose.Down)
            {
                GetUp(a);
            }
        }
    }
}

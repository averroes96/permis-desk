using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoEcole.Application
{
    /// <summary>A road arriving at a junction, named after where it comes from: a car "from the south" drives north.</summary>
    public enum Arm
    {
        North = 0,
        East = 1,
        South = 2,
        West = 3,
    }

    /// <summary>What a road user does at the junction.</summary>
    public enum Manoeuvre
    {
        Straight,
        Left,
        Right,

        /// <summary>A pedestrian walking across the arm they stand at.</summary>
        Cross,

        /// <summary>Entering a roundabout from an arm.</summary>
        Enter,

        /// <summary>Already driving round a roundabout.</summary>
        Ring,
    }

    public enum RoadUserKind
    {
        Car,

        /// <summary>An emergency vehicle on a call, siren and lights on.</summary>
        Emergency,
        Pedestrian,
    }

    /// <summary>What regulates an arm: nothing (priority to the right), a sign or a light.</summary>
    public enum ArmControl
    {
        None,
        Stop,
        GiveWay,

        /// <summary>The arm is the priority road: the others give way.</summary>
        Priority,
        GreenLight,
        RedLight,
    }

    public sealed class RoadUser
    {
        public RoadUser(string id, RoadUserKind kind, Arm from, Manoeuvre manoeuvre)
        {
            Id = id;
            Kind = kind;
            From = from;
            Manoeuvre = manoeuvre;
        }

        /// <summary>The letter the drawing shows: A, B, C… (P for a pedestrian).</summary>
        public string Id { get; }

        public RoadUserKind Kind { get; }

        /// <summary>The arm the user arrives by (a pedestrian: the arm they cross; on a roundabout's ring: the entry they pass next).</summary>
        public Arm From { get; }

        public Manoeuvre Manoeuvre { get; }

        public bool IsVehicle => Kind != RoadUserKind.Pedestrian;
    }

    /// <summary>A junction seen from above, with its users: what a "who goes first?" situation is made of.</summary>
    public sealed class Junction
    {
        public Junction(bool roundabout, IReadOnlyCollection<Arm> arms, IReadOnlyDictionary<Arm, ArmControl> controls, IReadOnlyList<RoadUser> users)
        {
            Roundabout = roundabout;
            Arms = arms;
            Controls = controls;
            Users = users;
        }

        public bool Roundabout { get; }

        /// <summary>The roads that meet: four at a crossroads, three at a T-junction.</summary>
        public IReadOnlyCollection<Arm> Arms { get; }

        public IReadOnlyDictionary<Arm, ArmControl> Controls { get; }

        public IReadOnlyList<RoadUser> Users { get; }

        public ArmControl ControlOf(Arm arm) => Controls.TryGetValue(arm, out var control) ? control : ArmControl.None;
    }

    /// <summary>
    /// Who goes first at a junction, under the Algerian road code (traffic keeps to the right). In order of strength:
    /// an emergency vehicle on a call; a pedestrian already crossing; on a roundabout, those already on the ring; then lights
    /// and signs (a red light waits for everyone, a STOP or give-way gives way to the arms without one); and between equals,
    /// the one turning left lets the oncoming traffic through, and everyone gives way to the one coming from their right.
    /// </summary>
    public static class JunctionRules
    {
        /// <summary>
        /// The users in the order they go, as groups of users that go together (they do not cross each other's path);
        /// null when nobody can go first (four cars at a crossroads without signs, each with someone on its right).
        /// </summary>
        public static IReadOnlyList<IReadOnlyList<string>>? PassingOrder(Junction junction)
        {
            var waiting = junction.Users.ToList();
            var order = new List<IReadOnlyList<string>>();
            while (waiting.Count > 0)
            {
                var free = waiting.Where(user => !waiting.Any(other => other != user && Crosses(junction, user, other) && GivesWay(junction, user, other)))
                    .ToList();
                if (free.Count == 0)
                {
                    return null;
                }

                order.Add(free.Select(user => user.Id).OrderBy(id => id, StringComparer.Ordinal).ToList());
                waiting.RemoveAll(free.Contains);
            }

            return order;
        }

        /// <summary>"C&gt;B&gt;A": C, then B, then A; "A+C&gt;B": A and C together, then B. Empty when nobody can go.</summary>
        public static string Format(IReadOnlyList<IReadOnlyList<string>>? order)
        {
            return order == null ? "" : string.Join(">", order.Select(group => string.Join("+", group)));
        }

        /// <summary>Whether the two users' paths cross or meet, so that one has to wait for the other.</summary>
        public static bool Crosses(Junction junction, RoadUser first, RoadUser second)
        {
            if (!first.IsVehicle && !second.IsVehicle)
            {
                return false;
            }

            if (!first.IsVehicle || !second.IsVehicle)
            {
                // A pedestrian crossing an arm is in the way of whoever drives in or out by that arm.
                var walker = first.IsVehicle ? second : first;
                var driver = first.IsVehicle ? first : second;
                return driver.From == walker.From || (!junction.Roundabout && Exit(driver) == walker.From);
            }

            if (junction.Roundabout)
            {
                // Simplified: whoever enters has the ring's traffic in front of them; two entries, or two cars on the ring, do not meet.
                return (first.Manoeuvre == Manoeuvre.Ring) != (second.Manoeuvre == Manoeuvre.Ring);
            }

            if (first.From == second.From)
            {
                return false; // one behind the other
            }

            // Around the junction, clockwise: each arm's way in (on its left, seen from the middle) then its way out.
            int wayIn(RoadUser user) => 2 * (int)user.From;
            int wayOut(RoadUser user) => 2 * (int)Exit(user) + 1;
            if (wayOut(first) == wayOut(second))
            {
                return true; // they leave by the same road
            }

            bool between(int point, int from, int to) => from < to ? point > from && point < to : point > from || point < to;
            var a = wayIn(first);
            var b = wayOut(first);
            return between(wayIn(second), a, b) != between(wayOut(second), a, b);
        }

        /// <summary>Whether <paramref name="user"/> has to let <paramref name="other"/> go first, their paths crossing.</summary>
        public static bool GivesWay(Junction junction, RoadUser user, RoadUser other)
        {
            var emergency = Compare(user.Kind == RoadUserKind.Emergency, other.Kind == RoadUserKind.Emergency);
            if (emergency != 0)
            {
                return emergency < 0;
            }

            var walking = Compare(!user.IsVehicle, !other.IsVehicle);
            if (walking != 0)
            {
                return walking < 0;
            }

            if (junction.Roundabout)
            {
                return user.Manoeuvre != Manoeuvre.Ring && other.Manoeuvre == Manoeuvre.Ring;
            }

            var rank = Rank(junction.ControlOf(user.From)).CompareTo(Rank(junction.ControlOf(other.From)));
            if (rank != 0)
            {
                return rank > 0;
            }

            var oncoming = (int)other.From == ((int)user.From + 2) % 4;
            if (oncoming && user.Manoeuvre == Manoeuvre.Left && other.Manoeuvre != Manoeuvre.Left)
            {
                return true;
            }

            if (oncoming && other.Manoeuvre == Manoeuvre.Left && user.Manoeuvre != Manoeuvre.Left)
            {
                return false;
            }

            // On my right: driving north from the south, the right is the east.
            return (int)other.From == ((int)user.From + 3) % 4;
        }

        /// <summary>The arm a vehicle leaves by.</summary>
        public static Arm Exit(RoadUser user) => user.Manoeuvre switch
        {
            Manoeuvre.Straight => (Arm)(((int)user.From + 2) % 4),
            Manoeuvre.Left => (Arm)(((int)user.From + 1) % 4),
            Manoeuvre.Right => (Arm)(((int)user.From + 3) % 4),
            _ => user.From,
        };

        /// <summary>How much an arm's sign or light makes its users wait: 0 none, 1 STOP or give way, 2 red light.</summary>
        private static int Rank(ArmControl control) => control switch
        {
            ArmControl.Stop => 1,
            ArmControl.GiveWay => 1,
            ArmControl.RedLight => 2,
            _ => 0,
        };

        /// <summary>1 when only the first has the advantage, -1 when only the second has it, 0 otherwise.</summary>
        private static int Compare(bool first, bool second) => first == second ? 0 : first ? 1 : -1;
    }
}

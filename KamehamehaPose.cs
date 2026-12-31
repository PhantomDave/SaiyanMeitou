using System.Collections.Concurrent;
using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;

namespace SaiyanMeitou;

// Drawing only: turns the bones of whoever is casting, over whatever animation is playing. Hands cupped at the right hip, then both hands out in front.
sealed class KamehamehaPose(Func<CharacterId, bool?> fired) : IPoseModifier // null: not casting, false: charging, true: the beam is out
{
    const float Quick = 14, Slow = 6; // how fast each second the arms thrust forward, and take or leave the pose

    // how much of the pose is on, how much of the thrust, when it was last moved and the point between the hands in the world
    readonly ConcurrentDictionary<CharacterId, (float On, float Thrust, double At, Vector3 Hands)> _state = [];

    public Vector3? HandsOf(CharacterId id) => _state.TryGetValue(id, out var state) ? state.Hands : null;

    public bool NeedsRepose(long characterKey, CharacterId? character) =>
        character is { } id && (_state.ContainsKey(id) || fired(id) is not null);

    public void AdjustPose(in PoseModifierContext context, PosedSkeleton pose)
    {
        if (context.Character is not { } id || context.IsPortrait) return;
        bool? now = fired(id);
        if (now is null && !_state.ContainsKey(id)) return;

        var (on, thrust, at, _) = _state.GetValueOrDefault(id, (0, 0, context.MotionSeconds, default));
        float passed = (float)Math.Clamp(context.MotionSeconds - at, 0, 0.1);
        on += ((now is null ? 0 : 1) - on) * (1 - MathF.Exp(-Slow * passed));
        if (now is { } out_) thrust += ((out_ ? 1 : 0) - thrust) * (1 - MathF.Exp(-Quick * passed));
        if (context.IsRagdoll || now is null && on < 0.02f)
        {
            _state.TryRemove(id, out _);
            return;
        }
        var between = Apply(pose, on, thrust);
        _state[id] = (on, thrust, context.MotionSeconds, Vector3.Transform(between, context.World));
    }

    // Model space: +X left, +Y up, +Z ahead, about 18 units tall. Returns the point between the hands.
    public static Vector3 Apply(PosedSkeleton pose, float on, float thrust)
    {
        if (pose.Bone("Bip01 Spine1") is not { } spine || pose.Bone("Bip01 Neck") is not { } neck) return default;

        // the chest winds up to the right and comes back with the thrust, the head keeps looking at the target
        var wind = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -0.7f * on * (1 - thrust));
        pose.Turn(spine, wind);
        pose.Turn(neck, Quaternion.Conjugate(wind));

        Vector3 ball = Vector3.Lerp(new(-3.6f, 10.6f, 0.6f), new(0, 14, 6.3f), thrust);
        // right hand below, left hand above, palms towards the ball, then the heels of the hands together and the palms ahead
        Arm("R", ball + Vector3.Lerp(new(0, -0.9f, -0.9f), new(-0.1f, -0.5f, -0.7f), thrust), new(-0.6f, -0.5f, -0.6f),
            Vector3.Lerp(Vector3.UnitZ, -Vector3.UnitY, thrust), Vector3.Lerp(Vector3.UnitY, Vector3.UnitZ, thrust));
        Arm("L", ball + Vector3.Lerp(new(0.9f, 0.9f, 0), new(0.1f, 0.5f, -0.7f), thrust), new(0.6f, -0.5f, 0),
            Vector3.Lerp(-Vector3.UnitX, Vector3.UnitY, thrust), Vector3.Lerp(-Vector3.UnitY, Vector3.UnitZ, thrust));
        return ball;

        void Arm(string side, Vector3 wrist, Vector3 elbowTowards, Vector3 fingers, Vector3 palm)
        {
            if (pose.Bone($"Bip01 {side} UpperArm") is not { } upper || pose.Bone($"Bip01 {side} Forearm") is not { } fore
                || pose.Bone($"Bip01 {side} Hand") is not { } hand) return;

            Vector3 shoulder = pose.Position(upper);
            float a = Vector3.Distance(shoulder, pose.Position(fore)), b = Vector3.Distance(pose.Position(fore), pose.Position(hand));
            Vector3 way = wrist - shoulder;
            float reach = Math.Clamp(way.Length(), Math.Abs(a - b) + 0.1f, (a + b) * 0.99f);
            way = Vector3.Normalize(way);
            Vector3 bend = Vector3.Normalize(elbowTowards - way * Vector3.Dot(elbowTowards, way));
            float along = (a * a + reach * reach - b * b) / (2 * reach);
            Vector3 elbow = shoulder + way * along + bend * MathF.Sqrt(Math.Max(0, a * a - along * along));

            Point(upper, fore, elbow - shoulder);
            Point(fore, hand, wrist - pose.Position(fore));

            // at rest the arms hang: fingers down, palms towards the body
            var turned = Quaternion.Conjugate(Frame(-Vector3.UnitY, side == "R" ? Vector3.UnitX : -Vector3.UnitX));
            var wanted = Frame(fingers, palm) * turned * Quaternion.Conjugate(pose.Rig.BindRotationInverse[hand]);
            pose.Turn(hand, Part(wanted * Quaternion.Conjugate(pose.Rotation(hand))));
        }

        void Point(int bone, int tip, Vector3 towards)
        {
            Vector3 from = Vector3.Normalize(pose.Position(tip) - pose.Position(bone)), to = Vector3.Normalize(towards);
            Vector3 axis = Vector3.Cross(from, to);
            if (axis.LengthSquared() < 1e-8f) return;
            pose.Turn(bone, Part(Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(Math.Clamp(Vector3.Dot(from, to), -1, 1)))));
        }

        Quaternion Part(Quaternion turn) => Quaternion.Slerp(Quaternion.Identity, turn, on);

        // the rotation that takes X to the fingers and Y as near as possible to the palm
        static Quaternion Frame(Vector3 fingers, Vector3 palm)
        {
            Vector3 x = Vector3.Normalize(fingers), z = Vector3.Normalize(Vector3.Cross(x, palm)), y = Vector3.Cross(z, x);
            return Quaternion.CreateFromRotationMatrix(new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1));
        }
    }
}

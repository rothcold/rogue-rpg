using Godot;

namespace ShiftingArena.Utilities;

public static class InputMath
{
    public const float StickDeadzone = 0.22f;

    public static Vector2 NormalizeMovement(Vector2 input)
    {
        return input.LengthSquared() > 1.0f ? input.Normalized() : input;
    }

    public static Vector3 CameraRelativeDirection(Vector2 input, Basis cameraBasis)
    {
        var right = new Vector3(cameraBasis.X.X, 0.0f, cameraBasis.X.Z).Normalized();
        var forward = new Vector3(-cameraBasis.Z.X, 0.0f, -cameraBasis.Z.Z).Normalized();
        var direction = (right * input.X) + (forward * -input.Y);
        return direction.LengthSquared() > 1.0f ? direction.Normalized() : direction;
    }

    public static bool IsValidStickInput(Vector2 input)
    {
        return input.LengthSquared() >= StickDeadzone * StickDeadzone;
    }

    public static bool TryIntersectHorizontalPlane(
        Vector3 rayOrigin,
        Vector3 rayDirection,
        float planeHeight,
        out Vector3 intersection)
    {
        intersection = Vector3.Zero;
        if (Mathf.Abs(rayDirection.Y) <= 0.0001f)
        {
            return false;
        }

        var distance = (planeHeight - rayOrigin.Y) / rayDirection.Y;
        if (distance <= 0.0f)
        {
            return false;
        }

        intersection = rayOrigin + (rayDirection * distance);
        return true;
    }
}

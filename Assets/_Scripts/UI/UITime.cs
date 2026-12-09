using System.Collections;
using UnityEngine;

/// <summary>
/// Unscaled (pause-proof) time for UI animations. Identical to Time.unscaledDeltaTime / unscaledTime
/// during normal play; while a frame-locked capture is running (Time.captureDeltaTime > 0, e.g. the
/// demo-video recorder) it advances by the capture step so UI motion matches the recorded game time.
/// </summary>
public static class UITime
{
    public static float DeltaTime => Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;

    public static float Now => Time.captureDeltaTime > 0f ? Time.frameCount * Time.captureDeltaTime : Time.unscaledTime;

    /// <summary>Drop-in for WaitForSecondsRealtime that also respects frame-locked capture.</summary>
    public static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += DeltaTime)
            yield return null;
    }
}

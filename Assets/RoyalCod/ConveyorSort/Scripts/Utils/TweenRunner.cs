// Runs reusable coroutine-based delays, movement, path following, and jump animations.

using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Splines;

namespace ConveyorSort
{
    public struct MoveAlongPathRequest
    {
        public MonoBehaviour Runner;
        public Transform Target;
        public Spline Path;
        public float Duration;
        public float Delay;
        public Action PreAction;
        public Action PostAction;
        public Func<bool> Condition;
        public bool IsPostActionByCondition;
    }

    public struct MoveToPosRequest
    {
        public MonoBehaviour Runner;
        public Transform Target;
        public Vector3 TargetPos;
        public float Duration;
    }

    public struct DoJumpRequest
    {
        public MonoBehaviour Runner;
        public Transform Target;
        public Vector3 EndPosition;
        public float JumpPower;
        public float Duration;
        public float Delay;
        public Vector3 EndEulerAngles;
        public Action PreAction;
        public Action PostAction;
    }

    public class TweenRunner : MonoBehaviour
    {
        public static Coroutine DoAfterDelay(MonoBehaviour runner, float delay, Action action)
        {
            if (!runner)
                return null;

            return runner.StartCoroutine(DoAfterDelayCoroutine());

            IEnumerator DoAfterDelayCoroutine()
            {
                var invokeTime = Time.timeAsDouble + Math.Max(0f, delay);

                while (Time.timeAsDouble < invokeTime)
                    yield return null;

                action?.Invoke();
            }
        }

        public static Coroutine MoveAlongPath(MoveAlongPathRequest request)
        {
            if (!request.Runner || !request.Target || request.Path == null)
                return null;

            return request.Runner.StartCoroutine(MoveAlongPathCoroutine());

            IEnumerator MoveAlongPathCoroutine()
            {

                
                var startTime = Time.timeAsDouble + Math.Max(0f, request.Delay);

                while (Time.timeAsDouble < startTime)
                    yield return null;

                if (!request.Target)
                    yield break;

                request.PreAction?.Invoke();

                if (request.Duration <= 0f)
                {
                    request.Target.position = request.Path.EvaluatePosition(1f);
                    request.PostAction?.Invoke();
                    yield break;
                }

                while (request.Target && (request.Condition == null || request.Condition()))
                {
                    var elapsed = Time.timeAsDouble - startTime;
                    var timeStep = Mathf.Clamp01((float)(elapsed / request.Duration));
                    var lookStep = Mathf.Clamp01(timeStep + 0.01f);

                    request.Target.position = request.Path.EvaluatePosition(timeStep);
                    request.Target.LookAt(request.Path.EvaluatePosition(lookStep));

                    if (timeStep >= 1f)
                        break;

                    yield return null;
                }

                if (!request.Target)
                    yield break;

                if (request is { IsPostActionByCondition: true, Condition: not null } && !request.Condition())
                    yield break;

                request.Target.position = request.Path.EvaluatePosition(1f);
                request.PostAction?.Invoke();
            }
        }

        public static Coroutine MoveToLocalPos(MoveToPosRequest request)
        {
            if (!request.Runner || !request.Target)
                return null;

            return request.Runner.StartCoroutine(MoveToLocalPosCoroutine());

            IEnumerator MoveToLocalPosCoroutine()
            {
                if (request.Duration <= 0f)
                {
                    request.Target.localPosition = request.TargetPos;
                    yield break;
                }

                var startLocalPos = request.Target.localPosition;
                var startTime = Time.timeAsDouble;

                while (request.Target)
                {
                    var elapsed = Time.timeAsDouble - startTime;
                    var t = Mathf.Clamp01((float)(elapsed / request.Duration));

                    request.Target.localPosition = Vector3.LerpUnclamped(startLocalPos, request.TargetPos, t);

                    if (t >= 1f)
                        break;

                    yield return null;
                }

                if (request.Target)
                    request.Target.localPosition = request.TargetPos;
            }
        }

        public static Coroutine MoveToWorldPos(MoveToPosRequest request)
        {
            if (!request.Runner || !request.Target)
                return null;

            return request.Runner.StartCoroutine(MoveToWorldPosCoroutine());

            IEnumerator MoveToWorldPosCoroutine()
            {
                if (request.Duration <= 0f)
                {
                    request.Target.position = request.TargetPos;
                    yield break;
                }

                var startWorldPos = request.Target.position;
                var startTime = Time.timeAsDouble;

                while (request.Target)
                {
                    var elapsed = Time.timeAsDouble - startTime;
                    var t = Mathf.Clamp01((float)(elapsed / request.Duration));

                    request.Target.position = Vector3.LerpUnclamped(startWorldPos, request.TargetPos, t);

                    if (t >= 1f)
                        break;

                    yield return null;
                }

                if (request.Target)
                    request.Target.position = request.TargetPos;
            }
        }

        public static Coroutine DoJump(DoJumpRequest request)
        {
            if (!request.Runner || !request.Target)
                return null;

            return request.Runner.StartCoroutine(DoJumpRoutine());

            IEnumerator DoJumpRoutine()
            {
                var target = request.Target;
                if (!target)
                    yield break;

                
                var startPosition = target.position;
                var startRotation = target.rotation;
                var startTime = Time.timeAsDouble + Math.Max(0f, request.Delay);

                while (Time.timeAsDouble < startTime)
                    yield return null;

                if (!target)
                    yield break;
                
                request.PreAction?.Invoke();

                var endRotation = Quaternion.Euler(request.EndEulerAngles);
                if (request.Duration <= 0f)
                {
                    target.position = request.EndPosition;
                    target.rotation = endRotation;
                    request.PostAction?.Invoke();
                    yield break;
                }

                while (target)
                {
                    var elapsed = Time.timeAsDouble - startTime;
                    var t = Mathf.Clamp01((float)(elapsed / request.Duration));
                    var linearPosition = Vector3.Lerp(startPosition, request.EndPosition, t);
                    var height = 4f * request.JumpPower * t * (1f - t);

                    target.position = linearPosition + Vector3.up * height;
                    target.rotation = Quaternion.Slerp(startRotation, endRotation, t);

                    if (t >= 1f)
                        break;

                    yield return null;
                }

                if (!target)
                    yield break;

                target.position = request.EndPosition;
                target.rotation = endRotation;
                request.PostAction?.Invoke();
            }
        }

    }
}
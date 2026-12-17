using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Controls natural NPC roaming behavior in the park.
/// Handles random destination picking, smooth movement, smooth turning,
/// natural idle pauses, and drives the Animator's Speed parameter.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(Animator))]
public class NPCNaturalRoamer : MonoBehaviour
{
    public enum RoamState
    {
        Idling,
        Walking
    }

    [Header("Movement Settings")]
    [Tooltip("Minimum walking speed in m/s (randomized per NPC for crowd diversity).")]
    public float minWalkSpeed = 1.15f;

    [Tooltip("Maximum walking speed in m/s.")]
    public float maxWalkSpeed = 1.45f;

    [Tooltip("How smoothly the NPC turns towards their movement direction.")]
    public float turnSpeed = 7.0f;

    [Tooltip("How quickly the agent accelerates to full speed.")]
    public float acceleration = 4.5f;

    [Tooltip("Stopping distance from destination.")]
    public float stoppingDistance = 0.45f;

    [Header("Wander Settings")]
    [Tooltip("Center of the wandering zone. If null, uses initial spawn position.")]
    public Transform wanderCenter;

    [Tooltip("Radius around the center within which the NPC roams.")]
    public float wanderRadius = 28.0f;

    [Tooltip("Minimum distance from current position for a new destination.")]
    public float minStepDistance = 5.0f;

    [Tooltip("Minimum time to pause/idle at each destination.")]
    public float minIdleDuration = 3.0f;

    [Tooltip("Maximum time to pause/idle at each destination.")]
    public float maxIdleDuration = 7.5f;

    [Header("Points of Interest (Optional)")]
    [Tooltip("Optional list of landmark transforms (benches, fountain, stage) to occasionally visit.")]
    public Transform[] pointsOfInterest;

    [Range(0f, 1f)]
    [Tooltip("Chance (0 to 1) to pick a Point of Interest instead of a purely random point.")]
    public float poiChance = 0.30f;

    [Header("Animation Settings")]
    [Tooltip("Animator float parameter that controls walk animation blending.")]
    public string speedParameter = "Speed";

    [Tooltip("Damping time when smoothing the Speed parameter in the Animator.")]
    public float speedDampTime = 0.15f;

    // Component references
    private NavMeshAgent agent;
    private Animator animator;
    private int speedHash;

    // Runtime state
    private RoamState currentState = RoamState.Idling;
    private float stateTimer = 0f;
    private float stuckTimer = 0f;
    private Vector3 spawnPosition;
    private Vector3 currentDestination;
    private float chosenWalkSpeed;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
        speedHash = Animator.StringToHash(speedParameter);
        spawnPosition = transform.position;

        // Configure NavMeshAgent for natural organic motion
        agent.updateRotation = false; // We handle smooth rotation in Update
        agent.updatePosition = true;
        agent.stoppingDistance = stoppingDistance;
        agent.acceleration = acceleration;
        agent.autoBraking = true;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;

        // Give each character a slightly unique walk speed and avoidance priority
        chosenWalkSpeed = Random.Range(minWalkSpeed, maxWalkSpeed);
        agent.speed = chosenWalkSpeed;
        agent.avoidancePriority = Random.Range(30, 70);

        // Turn off root motion so the NavMeshAgent cleanly drives translation
        animator.applyRootMotion = false;
    }

    private void Start()
    {
        // Stagger initial start times so characters don't all begin moving at the exact same moment
        currentState = RoamState.Idling;
        stateTimer = Random.Range(0.5f, 3.5f);
    }

    private void Update()
    {
        // 1. Smoothly rotate character toward movement velocity
        RotateTowardsVelocity();

        // 2. Drive the Animator's Speed parameter smoothly
        UpdateAnimator();

        // 3. State machine handling
        switch (currentState)
        {
            case RoamState.Walking:
                HandleWalkingState();
                break;

            case RoamState.Idling:
                HandleIdlingState();
                break;
        }
    }

    private void RotateTowardsVelocity()
    {
        Vector3 vel = agent.velocity;
        vel.y = 0f;

        if (vel.sqrMagnitude > 0.04f)
        {
            Quaternion targetRot = Quaternion.LookRotation(vel.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
        }
    }

    private void UpdateAnimator()
    {
        float currentSpeed = agent.velocity.magnitude;
        float normalizedSpeed = currentSpeed > 0.1f ? Mathf.Clamp01(currentSpeed / chosenWalkSpeed) : 0f;

        // Damped float ensures silky smooth transitions between idle and walk
        animator.SetFloat(speedHash, normalizedSpeed, speedDampTime, Time.deltaTime);
    }

    private void HandleWalkingState()
    {
        // Check if agent reached destination
        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance)
        {
            StartIdling();
            return;
        }

        // Anti-stuck watchdog: If character is blocked for more than 2.5 seconds, pick a new path
        if (agent.velocity.magnitude < 0.08f)
        {
            stuckTimer += Time.deltaTime;
            if (stuckTimer >= 2.5f)
            {
                stuckTimer = 0f;
                PickAndSetNewDestination();
            }
        }
        else
        {
            stuckTimer = 0f;
        }
    }

    private void HandleIdlingState()
    {
        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            PickAndSetNewDestination();
        }
    }

    private void StartIdling()
    {
        currentState = RoamState.Idling;
        stateTimer = Random.Range(minIdleDuration, maxIdleDuration);
        agent.ResetPath();
        stuckTimer = 0f;
    }

    private void PickAndSetNewDestination()
    {
        Vector3 center = wanderCenter != null ? wanderCenter.position : spawnPosition;

        for (int attempts = 0; attempts < 12; attempts++)
        {
            Vector3 targetCandidate;

            // Occasionally choose near a Point of Interest if configured
            if (pointsOfInterest != null && pointsOfInterest.Length > 0 && Random.value < poiChance)
            {
                Transform randomPoi = pointsOfInterest[Random.Range(0, pointsOfInterest.Length)];
                if (randomPoi != null)
                {
                    Vector2 offset2D = Random.insideUnitCircle * 3.0f;
                    targetCandidate = randomPoi.position + new Vector3(offset2D.x, 0, offset2D.y);
                }
                else
                {
                    targetCandidate = GetRandomWanderPoint(center);
                }
            }
            else
            {
                targetCandidate = GetRandomWanderPoint(center);
            }

            // Sample on NavMesh
            if (NavMesh.SamplePosition(targetCandidate, out NavMeshHit hit, 5.0f, NavMesh.AllAreas))
            {
                // Ensure sufficient step distance
                if (Vector3.Distance(transform.position, hit.position) >= minStepDistance)
                {
                    NavMeshPath path = new NavMeshPath();
                    if (agent.CalculatePath(hit.position, path) && path.status == NavMeshPathStatus.PathComplete)
                    {
                        currentDestination = hit.position;
                        agent.SetDestination(hit.position);
                        currentState = RoamState.Walking;
                        stuckTimer = 0f;
                        return;
                    }
                }
            }
        }

        // Fallback: If no distant point was found, wait briefly and try again
        stateTimer = 1.5f;
    }

    private Vector3 GetRandomWanderPoint(Vector3 center)
    {
        Vector2 circle = Random.insideUnitCircle * wanderRadius;
        return new Vector3(center.x + circle.x, center.y, center.z + circle.y);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 center = wanderCenter != null ? wanderCenter.position : (Application.isPlaying ? spawnPosition : transform.position);
        Gizmos.color = new Color(0.2f, 0.8f, 0.2f, 0.35f);
        Gizmos.DrawWireSphere(center, wanderRadius);

        if (currentState == RoamState.Walking)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(transform.position, currentDestination);
            Gizmos.DrawSphere(currentDestination, 0.3f);
        }
    }
}

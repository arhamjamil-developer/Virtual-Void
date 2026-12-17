using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Bridges movement from a NavMeshAgent on a Convai character to its child Animator.
/// Smoothly drives Speed and IsMoving parameters so the character properly transitions
/// between Idle, Walk, and Run animations, with organic turning towards velocity.
/// </summary>
public class ConvaiAgentLocomotionAnimator : MonoBehaviour
{
    [Header("Component References")]
    [Tooltip("The NavMeshAgent driving movement. If null, searched on this GameObject.")]
    [SerializeField] private NavMeshAgent agent;

    [Tooltip("The Animator component. If null, searched in children.")]
    [SerializeField] private Animator animator;

    [Header("Locomotion Tuning")]
    [Tooltip("Damp time for smoothing the Animator Speed parameter.")]
    public float speedDampTime = 0.15f;

    [Tooltip("Speed threshold (m/s) above which the character transitions from Walk to Run.")]
    public float runThreshold = 2.0f;

    [Tooltip("How smoothly the character rotates towards the movement direction.")]
    public float turnSpeed = 8.0f;

    [Tooltip("Whether to control character rotation via script instead of NavMeshAgent instant snap.")]
    public bool smoothRotation = true;

    // Parameter hashes
    private int speedHash;
    private int isMovingHash;
    private Vector3 lastPosition;

    private void Awake()
    {
        if (agent == null)
            agent = GetComponent<NavMeshAgent>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        speedHash = Animator.StringToHash("Speed");
        isMovingHash = Animator.StringToHash("IsMoving");

        if (agent != null && smoothRotation)
        {
            agent.updateRotation = false;
        }

        if (animator != null)
        {
            animator.applyRootMotion = false;
        }

        lastPosition = transform.position;
    }

    private void Update()
    {
        if (animator == null) return;

        // Determine current velocity
        float agentSpeed = 0f;
        Vector3 moveDir = Vector3.zero;

        if (agent != null && agent.enabled)
        {
            agentSpeed = agent.velocity.magnitude;
            moveDir = agent.velocity;
        }
        else
        {
            // Fallback for transform-based movement
            Vector3 delta = transform.position - lastPosition;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            agentSpeed = delta.magnitude / dt;
            moveDir = delta;
        }
        lastPosition = transform.position;

        // Smooth rotation towards movement direction
        if (smoothRotation && moveDir.sqrMagnitude > 0.04f)
        {
            moveDir.y = 0f;
            if (moveDir != Vector3.zero)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
            }
        }

        // Drive Animator Speed & IsMoving
        // When agent is walking (e.g. 1.2 - 1.5 m/s): Speed maps ~1.0 -> plays Walk
        // When agent is running (e.g. 3.0 - 3.5 m/s): Speed maps > 2.0 -> plays Run
        // When stationary: Speed damps to 0 -> plays Idle
        bool isMoving = agentSpeed > 0.1f;
        animator.SetFloat(speedHash, agentSpeed, speedDampTime, Time.deltaTime);
        animator.SetBool(isMovingHash, isMoving);
    }
}

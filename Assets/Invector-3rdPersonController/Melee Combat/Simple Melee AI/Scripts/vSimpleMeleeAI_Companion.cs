using System.Collections;
using UnityEngine;

namespace Invector.vCharacterController.AI
{
    public class vSimpleMeleeAI_Companion : vSimpleMeleeAI_Controller
    {
        [vEditorToolbar("Companion")]
        public string companionTag = "Player";
        public float companionMaxDistance = 10f;
        [Range(0f, 1.5f)]
        public float followSpeed = 1f;
        public float followStopDistance = 2f;
        [Range(0f, 1.5f)]
        public float moveToStopDistance = 0.5f;
        public Transform moveToTarget;

        public CompanionState companionState = CompanionState.Follow;
        public Transform companion;
        public bool debug = true;
        public UnityEngine.UI.Text debugUIText;

        public enum CompanionState
        {
            None, // this state works with AiController normal rotine
            Follow,
            MoveTo,
            Stay
        }

        protected float currentFollowSpeed = 1f;

        protected void LateUpdate()
        {
            CompanionInputs();
        }

        void CompanionInputs()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1))
            {
                companionState = CompanionState.Stay;
                agressiveAtFirstSight = false;
            }
            if (Input.GetKeyDown(KeyCode.Alpha2))
            {
                companionState = CompanionState.Follow;
                agressiveAtFirstSight = true;
            }
            if (Input.GetKeyDown(KeyCode.Alpha3))
            {
                agressiveAtFirstSight = !agressiveAtFirstSight;
            }
            if (Input.GetKeyDown(KeyCode.Alpha4) && moveToTarget != null)
            {
                SetMoveTo(moveToTarget);
                companionState = CompanionState.MoveTo;
                agressiveAtFirstSight = true;
            }
        }

        /// <summary>
        /// Gets the companion distance.
        /// </summary>
        /// <value>The companion distance.</value>
        float companionDistance
        {
            get { return companion != null ? Vector3.Distance(transform.position, companion.transform.position) : 0f; }
        }

        /// <summary>
        /// Gets a value indicating whether this <see cref="vSimpleMeleeAI_Companion"/> is near of companion. Relative to <see cref="companionMaxDistance"/>
        /// </summary>
        /// <value><c>true</c> if near of companion; otherwise, <c>false</c>.</value>
        bool nearOfCompanion
        {
            get
            {
                var value = ((companion != null && companion.gameObject.activeSelf && companionDistance < companionMaxDistance) || (companion == null || !companion.gameObject.activeSelf));
                return value;
            }
        }

        /// <summary>
        /// Sets the target Move to.
        /// </summary>
        /// <param name="_target">Target.</param>
        public void SetMoveTo(Transform _target)
        {
            companionState = CompanionState.MoveTo;
            moveToTarget = _target;
        }

        #region Override Ai Controller rotine
        protected override void Start()
        {
            if (currentHealth <= 0)
            {
                currentHealth = maxHealth > 0 ? maxHealth : 100f;
            }

            if (sphereSensor == null)
            {
                sphereSensor = GetComponentInChildren<vSimpleMeleeAI_SphereSensor>();
            }
            if (sphereSensor != null && sphereSensor.root == null)
            {
                sphereSensor.root = transform;
            }

            if (companion == null)
            {
                try
                {
                    var players = GameObject.FindGameObjectsWithTag(companionTag);
                    foreach (var p in players)
                    {
                        if (p.GetComponent<Invector.vCharacterController.vThirdPersonController>() != null ||
                            p.GetComponent<Invector.vCharacterController.vCharacter>() != null)
                        {
                            companion = p.transform;
                            break;
                        }
                    }
                    if (companion == null && players.Length > 0)
                    {
                        companion = players[0].transform;
                    }
                }
                catch (UnityException e)
                {
                    Debug.LogWarning("AICompanion Cant find the " + companionTag + ": " + e.Message);
                }
            }

            if (companion == null)
            {
                companionState = CompanionState.None;
                Debug.LogWarning("AICompanion Cant find the " + companionTag);
            }

            Init();
            agent.enabled = true;
            StartCoroutine(CompanionStateRoutine());
            StartCoroutine(FindTarget());
            StartCoroutine(DestinationBehaviour());
        }

        /// <summary>
        /// Protects the companion player by detecting any hostile enemies threatening the player.
        /// </summary>
        protected void DefendCompanion()
        {
            if (!agressiveAtFirstSight || companion == null || !companion.gameObject.activeSelf)
                return;

            if (currentTarget.transform == null || currentTarget.character == null || currentTarget.character.currentHealth <= 0)
            {
                var colliders = Physics.OverlapSphere(companion.position, maxDetectDistance, layersToDetect);
                float closestDist = float.MaxValue;
                Transform bestTarget = null;
                vIHealthController bestHealth = null;

                for (int i = 0; i < colliders.Length; i++)
                {
                    var col = colliders[i];
                    if (col == null || col.transform == transform || col.transform == companion) continue;

                    var enemyAI = col.GetComponentInParent<vSimpleMeleeAI_Controller>();
                    if (enemyAI == null || enemyAI.transform == transform || enemyAI.transform == companion) continue;

                    if (tagsToDetect != null && (tagsToDetect.Contains(enemyAI.gameObject.tag) || tagsToDetect.Contains(col.gameObject.tag)))
                    {
                        if (!enemyAI.agressiveAtFirstSight)
                        {
                            // Enemy is not aggressive, do not provoke
                            continue;
                        }

                        var health = enemyAI.GetComponent<vIHealthController>();
                        if (health != null && health.currentHealth > 0)
                        {
                            float d = Vector3.Distance(transform.position, enemyAI.transform.position);
                            if (d < closestDist)
                            {
                                closestDist = d;
                                bestTarget = enemyAI.transform;
                                bestHealth = health;
                            }
                        }
                    }
                }

                if (bestTarget != null)
                {
                    currentTarget.transform = bestTarget;
                    currentTarget.character = bestHealth;
                    currentTarget.colliderTarget = bestTarget.GetComponent<Collider>();
                    canSeeTarget = true;
                }
            }
        }

        /// <summary>
        /// override <see cref="vSimpleMeleeAI_Companion.StateRoutine()"/>
        /// ps: this rotine work with internal while loop
        /// </summary>
        /// <returns></returns>
        protected IEnumerator CompanionStateRoutine()
        {
            while (this.enabled)
            {
                yield return new WaitForEndOfFrame();
                System.Text.StringBuilder debugString = new System.Text.StringBuilder();
                debugString.AppendLine("----DEBUG----");
                debugString.AppendLine("Agressive : " + agressiveAtFirstSight);

                CheckIsOnNavMesh();
                CheckAutoCrouch();
                SetTarget();
                DefendCompanion();

                //Companion Behavior (override Aicontroller Behavior)
                switch (companionState)
                {
                    #region Companion rotine
                    case CompanionState.Follow:
                        if (canSeeTarget && nearOfCompanion)
                        {
                            yield return StartCoroutine(base.Chase());
                        }
                        else
                        {
                            yield return StartCoroutine(FollowCompanion());
                        }

                        debugString.AppendLine(canSeeTarget && nearOfCompanion ? "Chase/Follow" : "Follow");

                        break;
                    case CompanionState.MoveTo:
                        if (canSeeTarget)
                        {
                            yield return StartCoroutine(base.Chase());
                        }
                        else
                        {
                            yield return StartCoroutine(MoveTo());
                        }

                        debugString.AppendLine(canSeeTarget ? "Chase/MoveTo" : "MoveTo");
                        break;
                    case CompanionState.Stay:
                        if (canSeeTarget)
                        {
                            yield return StartCoroutine(base.Chase());
                        }
                        else
                        {
                            yield return StartCoroutine(Stay());
                        }

                        debugString.AppendLine(canSeeTarget ? "Chase/Stay" : "Stay");
                        break;
                    #endregion
                    case CompanionState.None:
                        //Aicontroller Behavior
                        #region Ai controller Normal Rotine
                        debugString.AppendLine("None : using normal AI routine");
                        switch (currentState)
                        {
                            case AIStates.Idle:
                                debugString.AppendLine("idle");
                                yield return StartCoroutine(base.Idle());
                                break;
                            case AIStates.Chase:
                                yield return StartCoroutine(base.Chase());
                                break;
                            case AIStates.Wander:
                                yield return StartCoroutine(base.Wander());
                                break;
                        }
                        break;
                        #endregion
                }
                if (debugUIText != null && debug)
                {
                    debugUIText.text = debugString.ToString();
                }
            }
        }

        /// <summary>
        /// override <see cref="vSimpleMeleeAI_Companion.Idle()"/>
        /// </summary>
        /// <returns></returns>
        protected IEnumerator Stay()
        {
            if (companion != null)
            {
                agent.speed = Mathf.Lerp(agent.speed, 0, 2f * Time.deltaTime);
            }
            else
            {
                yield return StartCoroutine(Idle());
            }
        }

        protected override void SetAgressive(bool value)
        {
            if (companionState != CompanionState.Follow)
            {
                base.SetAgressive(value);
            }
        }

        protected override void SetTarget()
        {
            base.SetTarget();
            if (currentTarget.transform != null)
            {
                var enemyAI = currentTarget.transform.GetComponent<vSimpleMeleeAI_Controller>();
                if (enemyAI != null && !enemyAI.agressiveAtFirstSight)
                {
                    currentTarget.transform = null;
                    currentTarget.character = null;
                    currentTarget.colliderTarget = null;
                    canSeeTarget = false;
                }
            }
        }

        public override void TakeDamage(vDamage damage)
        {
            base.TakeDamage(damage);
            if (damage.sender != null)
            {
                SetCurrentTarget(damage.sender);
                canSeeTarget = true;
            }
        }
        #endregion

        #region Companion rotine
        /// <summary>
        /// Follows the companion.
        /// </summary>
        /// <returns>The companion.</returns>
        IEnumerator FollowCompanion()
        {
            while (!agent.enabled || currentHealth <= 0)
            {
                yield return null;
            }

            // check if companion exist in Scene to work follow rotine
            if (companion != null && companion.gameObject.activeSelf)
            {
                float dist = companionDistance;
                float targetSpeed = followSpeed;
                if (dist > followStopDistance + 3.5f)
                {
                    targetSpeed = 2.4f; // run to catch up
                }
                else if (dist > followStopDistance + 1.2f)
                {
                    targetSpeed = 1.3f; // walk
                }
                else if (dist <= followStopDistance)
                {
                    targetSpeed = 0f; // close enough, stop smoothly
                }

                currentFollowSpeed = targetSpeed;
                agent.speed = Mathf.Lerp(agent.speed, targetSpeed, 10f * Time.deltaTime);
                agent.stoppingDistance = followStopDistance;
                destination = companion.position;
                UpdateDestination(companion.position);
            }
            else // go to start position case companion dont exist
            {
                currentFollowSpeed = moveToSpeed;
                agent.speed = Mathf.Lerp(agent.speed, moveToSpeed, 10f * Time.deltaTime);
                agent.stoppingDistance = moveToStopDistance;
                destination = startPosition;
                UpdateDestination(startPosition);
            }
        }

        /// <summary>
        /// Moves to target applied from <see cref="SetMoveTo"/>
        /// </summary>
        /// <returns>The to.</returns>
        IEnumerator MoveTo()
        {
            while (!agent.enabled || currentHealth <= 0)
            {
                yield return null;
            }

            agent.speed = Mathf.Lerp(agent.speed, moveToSpeed, 2f * Time.deltaTime);
            agent.stoppingDistance = moveToStopDistance;
            destination = moveToTarget.position;
            // update destination to moveTo target position
            UpdateDestination(moveToTarget.position);
            // check if can see some target (included from SetUpTarget method)
            if (canSeeTarget && nearOfCompanion)
            {
                currentState = AIStates.Chase;
            }
        }

        protected override float maxSpeed
        {
            get
            {
                if (companionState != CompanionState.None)
                {
                    return companionState == CompanionState.Follow ? currentFollowSpeed : companionState == CompanionState.MoveTo ? moveToSpeed : 0;
                }
                return base.maxSpeed;
            }
        }
        #endregion
    }
}
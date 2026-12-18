using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Arena
{
    public class PlayerSliding : MonoBehaviour
    {
        [Header("KeyBinds")]
        public KeyCode slideKey;

        [Header("References")]
        public Transform orientation;
        public Transform playerObj;
        private Rigidbody rb;
        private PlayerMovement pm;

        [Header("Sliding")]
        public float maxSlideTime;
        public float slideForce;
        private float slideTimer;

        public float slideYscale;
        private float startYScale;

        //private bool sliding = false;
        private Vector2 keyInput;

        private void Start()
        {
            rb = GetComponent<Rigidbody>();
            pm = GetComponent<PlayerMovement>();

            startYScale = playerObj.localScale.y;
        }

        private void Update()
        {
            keyInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            keyInput = keyInput.normalized;

            if (Input.GetKeyDown(slideKey) && (keyInput.x != 0 || keyInput.y != 0) && pm.IsPlayerGrounded() && pm.isSprinting)
            {
                StartSlide();
            }

            if (Input.GetKeyUp(slideKey) && pm.isSliding)
            {
                StopSlide();
            }

        }
        private void FixedUpdate()
        {
            if (pm.isSliding)
                SlidingMovement();
        }

        /// <summary>
        /// Sets the bool checks, timers, crouch scale and adds force.
        /// </summary>
        private void StartSlide()
        {
            pm.isSliding = true;

            transform.localScale = new Vector3(transform.localScale.x, slideYscale, transform.localScale.z);
            rb.AddForce(Vector3.down * 5f, ForceMode.Impulse);
            slideTimer = maxSlideTime;
        }
        /// <summary>
        /// Called in Update - Keeps track of slide timers and slope forces
        /// </summary>
        private void SlidingMovement()
        {
            Vector3 inputDirection = orientation.forward * keyInput.y + orientation.right * keyInput.x;

            //sliding normal i.e on flat planes and not on slopes
            if (!pm.OnSlope() || rb.linearVelocity.y > -0.1f)
            {
                rb.AddForce(inputDirection.normalized * slideForce, ForceMode.Force);
                slideTimer -= Time.deltaTime;
            }
            //slide down the slope
            else
            {
                rb.AddForce(pm.GetSlopeMoveDirection(inputDirection) * slideForce, ForceMode.Force);
            }
            if (slideTimer <= 0)
                StopSlide();
        }
        /// <summary>
        /// Resets all bool checks, crouch scale etc
        /// </summary>
        private void StopSlide()
        {
            pm.isSliding = false;
            transform.localScale = new Vector3(transform.localScale.x, startYScale, transform.localScale.z);
            pm.SetCrouch(false);
            //rb.AddForce(Vector3.down * 5f, ForceMode.Impulse);
        }
    }
}


using UnityEngine;
using Leap;
using System.Linq;

/// <summary>
/// Calibrates the ground truth hand by aligning a virtual AprilTag with a physical one
/// using the recommended event-driven Leap Motion API.
///
/// HOW TO USE:
/// 1.  Attach this script to the same GameObject that has "GroundTruthRecorder.cs".
/// 2.  Create a virtual representation of your AprilTag and make it a child of your "Ground Truth Hand Root".
/// 3.  In the Inspector:
///     - Assign the "Ground Truth Hand Root" and "Virtual April Tag" transforms.
///     - Set the "Target April Tag ID" to match your physical tag.
/// 4.  Run the scene, ensure the Leap camera can see the physical AprilTag.
/// 5.  Press the Calibration Key to align the virtual hand to the real-world tag.
/// </summary>
[RequireComponent(typeof(GroundTruthRecorder))]
public class HandCalibrator : MonoBehaviour
{
    [Header("Calibration Setup")]
    [Tooltip("The root Transform of the entire ground truth hand object. This is the object that will be moved and rotated.")]
    public Transform groundTruthHandRoot;

    [Tooltip("A Transform representing the AprilTag's position and orientation relative to the ground truth hand root.")]
    public Transform virtualAprilTag;

    [Tooltip("The ID of the physical AprilTag to use for calibration.")]
    public int targetAprilTagID = 0;

    [Header("Controls")]
    [Tooltip("Press this key to perform the calibration.")]
    public KeyCode calibrationKey = KeyCode.C;

    private LeapServiceProvider leapProvider;
    private Controller leapController;

    // Variables to store the latest pose from the event
    private Vector3 latestTagPosition;
    private Quaternion latestTagRotation;
    private bool isTagTracked = false;
    private float lastTimeTagSeen;
    private const float TAG_TIMEOUT = 0.5f; // Seconds

    void Start()
    {
        // It's better practice to find the provider directly instead of relying on the other component
        leapProvider = FindFirstObjectByType<LeapServiceProvider>();

        if (leapProvider == null)
        {
            Debug.LogError("LeapServiceProvider not found. Please ensure one is in the scene.", this);
            enabled = false;
            return;
        }

        // Per the API documentation, get the controller and subscribe to the event.
        leapController = leapProvider.GetLeapController();
        if (leapController != null)
        {
            leapController.FiducialPose += HandleFiducialPose;
        }
    }

    void OnDestroy()
    {
        // Unsubscribe from the event when the object is destroyed to prevent memory leaks
        if (leapController != null)
        {
            leapController.FiducialPose -= HandleFiducialPose;
        }
    }

    /// <summary>
    /// This method is called automatically by the Leap Service whenever an AprilTag is detected.
    /// </summary>
    private void HandleFiducialPose(object sender, FiducialPoseEventArgs e)
    {
        if (e.id == targetAprilTagID)
        {
            // Update the stored pose with the latest data from the event
            latestTagPosition = e.fiducialpose.position;
            latestTagRotation = e.fiducialPose.pose.rotation;
            lastTimeTagSeen = Time.time;
            isTagTracked = true;
        }
    }

    void Update()
    {
        // If the tag hasn't been seen recently, mark it as untracked.
        if (isTagTracked && (Time.time - lastTimeTagSeen > TAG_TIMEOUT))
        {
            isTagTracked = false;
        }

        if (Input.GetKeyDown(calibrationKey))
        {
            PerformCalibration();
        }
    }

    /// <summary>
    /// Aligns the virtual hand rig to the last known pose of the target AprilTag.
    /// </summary>
    [ContextMenu("Perform Calibration Now")]
    public void PerformCalibration()
    {
        if (groundTruthHandRoot == null || virtualAprilTag == null)
        {
            Debug.LogError("Ground Truth Hand Root and/or Virtual April Tag are not assigned in the Inspector.");
            return;
        }

        if (!isTagTracked)
        {
            Debug.LogWarning($"Calibration key pressed, but AprilTag with ID {targetAprilTagID} is not currently tracked.");
            return;
        }

        // --- 1. Use the stored Target Transform from the event handler ---
        Vector3 targetPosition = latestTagPosition;
        Quaternion targetRotation = latestTagRotation;

        // --- 2. Calculate the required transformation for the ROOT object ---
        Quaternion deltaRotation = targetRotation * Quaternion.Inverse(virtualAprilTag.rotation);
        Quaternion newRootRotation = deltaRotation * groundTruthHandRoot.rotation;

        Vector3 rootToTagOffset = virtualAprilTag.position - groundTruthHandRoot.position;
        Vector3 newRootPosition = targetPosition - (deltaRotation * rootToTagOffset);

        // --- 3. Apply Transformation to the Root ---
        groundTruthHandRoot.position = newRootPosition;
        groundTruthHandRoot.rotation = newRootRotation;

        Debug.Log($"<color=lime>Calibration complete: Aligned to AprilTag ID {targetAprilTagID}.</color>");
    }
}


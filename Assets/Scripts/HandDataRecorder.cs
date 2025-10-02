// If you encounter a compiler error on the line "using Leap.Unity;",
// it means your project's Assembly Definition (.asmdef) file is missing a
// reference to the "Leap.Unity" assembly. The correct solution is to add
// this reference, as described in the Troubleshooting section of the instructions.
using UnityEngine;
using System.Collections;
using System.IO;
using System;
using Leap;

/// <summary>
/// This script records hand joint data from a Leap Motion controller
/// and saves it to a CSV file at a regular interval.
/// </summary>
public class HandDataRecorder : MonoBehaviour
{
    [Tooltip("The provider of Leap Motion hand tracking data. If left null, it will be found automatically.")]
    public LeapProvider leapProvider;

    [Tooltip("The time in seconds between each data recording.")]
    public float recordingInterval = 2.0f;

    [Tooltip("Check this to record positions in Unity's world space. Uncheck for positions relative to the Leap Provider.")]
    public bool recordWorldPositions = false;

    [Tooltip("Check this to record the Leap Provider's transformation matrix (extrinsic camera parameters) for each frame.")]
    public bool recordCameraMatrix = false;

    private const string FILE_NAME = "HandTrackingData.csv";
    private string filePath;

    void Start()
    {
        // If the LeapProvider is not assigned in the Inspector, try to find one in the scene.
        if (leapProvider == null)
        {
            // Using FindFirstObjectByType which is the modern replacement for FindObjectOfType.
            leapProvider = FindFirstObjectByType<LeapProvider>();
            if (leapProvider == null)
            {
                Debug.LogError("LeapProvider not found. Please add a LeapProvider (like LeapXRServiceProvider) to your scene or assign it in the Inspector.");
                enabled = false; // Disable this script if no provider is available.
                return;
            }
        }

        // Set the file path in a persistent directory that works across different operating systems.
        filePath = Path.Combine(Application.persistentDataPath, FILE_NAME);
        Debug.Log($"Hand data will be saved to: {filePath}");

        // Start the coroutine that will handle the timed recording.
        StartCoroutine(RecordDataRoutine());
    }

    /// <summary>
    /// A coroutine that repeatedly calls the data saving method based on the recordingInterval.
    /// </summary>
    private IEnumerator RecordDataRoutine()
    {
        while (true)
        {
            SaveCurrentHandData();
            yield return new WaitForSeconds(recordingInterval);
        }
    }

    /// <summary>
    /// Gathers current hand data from the LeapProvider and appends it to a CSV file.
    /// Each joint position is saved as a new row in the file.
    /// </summary>
    private void SaveCurrentHandData()
    {
        Frame currentFrame = leapProvider.CurrentFrame;

        if (currentFrame == null || currentFrame.Hands.Count == 0)
        {
            return; // No hands detected, nothing to save.
        }

        try
        {
            // Check if the file exists to determine if we need to write the header.
            bool fileExists = File.Exists(filePath);

            // Open the file in append mode. This will create the file if it doesn't exist.
            using (StreamWriter writer = new StreamWriter(filePath, true))
            {
                if (!fileExists)
                {
                    // If the file is new, write the header row.
                    writer.WriteLine("Timestamp,HandType,HandConfidence,JointGroup,JointType,PosX,PosY,PosZ");
                }

                string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                string coordinateSystem = recordWorldPositions ? "World" : "LeapProvider_Local";

                Transform leapProviderTransform = leapProvider.transform;
                
                // Process each hand detected in the frame.
                foreach (Hand hand in currentFrame.Hands)
                {
                    string handType = hand.IsLeft ? "Left" : "Right";
                    float confidence = hand.Confidence;

                    // A local helper function to format and write a single line of CSV data.
                    Action<string, string, Vector3> writeJointData = (jointGroup, jointType, localPosition) =>
                    {
                        Vector3 positionToRecord = localPosition;

                        if (recordWorldPositions)
                        {
                            positionToRecord = leapProviderTransform.TransformPoint(localPosition);
                        }

                        string csvLine = $"{timestamp},{coordinateSystem},{handType},{confidence:F2},{jointGroup},{jointType},{positionToRecord.x:F3},{positionToRecord.y:F3},{positionToRecord.z:F3}";

         

                        writer.WriteLine(csvLine);
                    };

                    // Write data for the palm and wrist.
                    writeJointData("Palm", "Wrist", hand.WristPosition);
                    writeJointData("Palm", "PalmCenter", hand.PalmPosition);

                    // Write data for each finger joint.
                    foreach (Finger finger in hand.fingers)
                    {
                        string fingerName = finger.Type.ToString();

                        Bone metacarpal = finger.GetBone(Bone.BoneType.METACARPAL);
                        Bone proximal = finger.GetBone(Bone.BoneType.PROXIMAL);
                        Bone intermediate = finger.GetBone(Bone.BoneType.INTERMEDIATE);
                        Bone distal = finger.GetBone(Bone.BoneType.DISTAL);

                        // The joints are located at the start ("previous joint") of each bone,
                        // with the fingertip being at the end ("next joint") of the distal bone.
                        writeJointData(fingerName, "MCP", metacarpal.PrevJoint);
                        writeJointData(fingerName, "PIP", proximal.PrevJoint);
                        writeJointData(fingerName, "DIP", intermediate.PrevJoint);
                        writeJointData(fingerName, "TIP", distal.NextJoint);
                    }
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"Error writing to hand data CSV file: {e.Message}");
        }
    }
}


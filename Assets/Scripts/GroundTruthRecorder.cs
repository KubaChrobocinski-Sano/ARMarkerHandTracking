using UnityEngine;
using System.IO;
using System.Collections.Generic;
using Leap;

/// <summary>
/// Records multiple poses for a "ground truth" hand AND a Leap Motion tracked hand during a session.
/// It saves all recorded data into two single, persistent JSON files for the entire session.
/// The script toggles recording on/off with a key press.
///
/// HOW TO USE:
/// 1.  Attach this script to a manager GameObject.
/// 2.  Assign your ground truth joint transforms in the Inspector.
/// 3.  Ensure a LeapProvider is in the scene.
/// 4.  Run the scene. Press the Record Key (default 'R') to start recording poses at the specified interval.
/// 5.  Press the key again to stop recording. The final JSON files will be ready for processing.
/// 6.  The file paths (GroundTruth_Session.json & LeapData_Session.json) are logged to the console.
/// </summary>
public class GroundTruthRecorder : MonoBehaviour
{
    [Header("Leap Motion Settings")]
    [Tooltip("The provider of Leap Motion hand tracking data. If left null, it will be found automatically.")]
    public LeapProvider leapProvider;

    [Header("Save Settings")]
    [Tooltip("Press this key to toggle recording.")]
    public KeyCode recordKey = KeyCode.R;
    [Tooltip("The time in seconds between each data recording when active.")]
    public float recordingInterval = 2.0f;

    [Header("Ground Truth Hand Joint Transforms")]
    public Transform wrist;
    public FingerJoints thumb;
    public FingerJoints indexFinger;
    public FingerJoints middleFinger;
    public FingerJoints ringFinger;
    public FingerJoints pinkyFinger;

    [System.Serializable]
    public class FingerJoints
    {
        public Transform MCP; public Transform PIP; public Transform DIP; public Transform Tip;
    }

    #region Data Structures for Serialization
    // Root objects for the final JSON files to ensure correct structure
    [System.Serializable] private class GroundTruthPoseList { public List<GroundTruthHandData> poses = new List<GroundTruthHandData>(); }
    [System.Serializable] private class LeapFrameList { public List<LeapFrameData> frames = new List<LeapFrameData>(); }

    [System.Serializable] private class GroundTruthHandData { public string recordingTimestamp; public Vector3 wristPosition; public RecordedFingerData thumb; public RecordedFingerData index; public RecordedFingerData middle; public RecordedFingerData ring; public RecordedFingerData pinky; }
    [System.Serializable] private class LeapFrameData { public string recordingTimestamp; public List<LeapHandData> hands = new List<LeapHandData>(); }
    [System.Serializable] private class LeapHandData { public bool isLeft; public float confidence; public Vector3 wristPosition; public RecordedFingerData thumb; public RecordedFingerData index; public RecordedFingerData middle; public RecordedFingerData ring; public RecordedFingerData pinky; }
    [System.Serializable] private class RecordedFingerData { public Vector3 mcpPosition; public Vector3 pipPosition; public Vector3 dipPosition; public Vector3 tipPosition; }
    #endregion

    private const string GT_FILENAME = "GroundTruth_Session.json";
    private const string LEAP_FILENAME = "LeapData_Session.json";

    private bool isRecording = false;
    private Coroutine recordingCoroutine;

    private GroundTruthPoseList allGroundTruthPoses;
    private LeapFrameList allLeapFrames;

    void Start()
    {
        if (leapProvider == null)
        {
            leapProvider = FindFirstObjectByType<LeapProvider>();
            if (leapProvider == null)
            {
                Debug.LogError("LeapProvider not found. Please assign it or add one to the scene.");
                enabled = false;
                return;
            }
        }
        InitializeDataLists();
    }

    void Update()
    {
        if (Input.GetKeyDown(recordKey))
        {
            ToggleRecording();
        }
    }

    private void InitializeDataLists()
    {
        allGroundTruthPoses = new GroundTruthPoseList();
        allLeapFrames = new LeapFrameList();
    }

    private void ToggleRecording()
    {
        isRecording = !isRecording;

        if (isRecording)
        {
            Debug.Log($"<color=yellow>Started recording...</color> Press '{recordKey}' again to stop.");
            InitializeDataLists(); // Clear previous session data
            recordingCoroutine = StartCoroutine(RecordDataRoutine());
        }
        else
        {
            Debug.Log("<color=yellow>Stopped recording. Saving session data...</color>");
            if (recordingCoroutine != null)
            {
                StopCoroutine(recordingCoroutine);
                recordingCoroutine = null;
            }
            SaveSessionData();
        }
    }

    private System.Collections.IEnumerator RecordDataRoutine()
    {
        while (isRecording)
        {
            RecordSynchronizedPoses();
            yield return new WaitForSeconds(recordingInterval);
        }
    }

    private void RecordSynchronizedPoses()
    {
        string isoTimestamp = System.DateTime.Now.ToString("o");

        // --- Record Ground Truth Data ---
        var handData = new GroundTruthHandData
        {
            recordingTimestamp = isoTimestamp,
            wristPosition = GetPosition(wrist),
            thumb = CreateFingerDataFromTransforms(thumb),
            index = CreateFingerDataFromTransforms(indexFinger),
            middle = CreateFingerDataFromTransforms(middleFinger),
            ring = CreateFingerDataFromTransforms(ringFinger),
            pinky = CreateFingerDataFromTransforms(pinkyFinger)
        };
        allGroundTruthPoses.poses.Add(handData);


        // --- Record Leap Motion Data ---
        Frame currentFrame = leapProvider.CurrentFrame;
        LeapFrameData leapFrameData = new LeapFrameData { recordingTimestamp = isoTimestamp };
        if (currentFrame != null && currentFrame.Hands.Count > 0)
        {
            foreach (var hand in currentFrame.Hands)
            {
                var leapHand = new LeapHandData
                {
                    isLeft = hand.IsLeft,
                    confidence = hand.Confidence,
                    wristPosition = hand.WristPosition,
                    thumb = CreateFingerDataFromLeap(hand.GetFinger(Finger.FingerType.THUMB)),
                    index = CreateFingerDataFromLeap(hand.GetFinger(Finger.FingerType.INDEX)),
                    middle = CreateFingerDataFromLeap(hand.GetFinger(Finger.FingerType.MIDDLE)),
                    ring = CreateFingerDataFromLeap(hand.GetFinger(Finger.FingerType.RING)),
                    pinky = CreateFingerDataFromLeap(hand.GetFinger(Finger.FingerType.PINKY)),
                };
                leapFrameData.hands.Add(leapHand);
            }
        }
        allLeapFrames.frames.Add(leapFrameData);
    }

    private void SaveSessionData()
    {
        // Ground Truth File
        string gtPath = Path.Combine(Application.persistentDataPath, GT_FILENAME);
        string gtJson = JsonUtility.ToJson(allGroundTruthPoses, true);
        File.WriteAllText(gtPath, gtJson);
        Debug.Log($"<color=lime>Ground truth session saved to:</color>\n{gtPath}");

        // Leap Motion File
        string leapPath = Path.Combine(Application.persistentDataPath, LEAP_FILENAME);
        string leapJson = JsonUtility.ToJson(allLeapFrames, true);
        File.WriteAllText(leapPath, leapJson);
        Debug.Log($"<color=cyan>Leap Motion session saved to:</color>\n{leapPath}");
    }


    private RecordedFingerData CreateFingerDataFromTransforms(FingerJoints joints)
    {
        return new RecordedFingerData
        {
            mcpPosition = GetPosition(joints.MCP),
            pipPosition = GetPosition(joints.PIP),
            dipPosition = GetPosition(joints.DIP),
            tipPosition = GetPosition(joints.Tip)
        };
    }

    private RecordedFingerData CreateFingerDataFromLeap(Finger finger)
    {
        if (finger == null) return new RecordedFingerData();
        return new RecordedFingerData
        {
            mcpPosition = finger.GetBone(Bone.BoneType.METACARPAL).PrevJoint,
            pipPosition = finger.GetBone(Bone.BoneType.PROXIMAL).PrevJoint,
            dipPosition = finger.GetBone(Bone.BoneType.INTERMEDIATE).PrevJoint,
            tipPosition = finger.GetBone(Bone.BoneType.DISTAL).NextJoint
        };
    }

    private Vector3 GetPosition(Transform t)
    {
        return t != null ? t.position : Vector3.zero;
    }
}


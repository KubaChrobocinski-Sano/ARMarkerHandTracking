using UnityEngine;
using System.Text;
using System.IO; // Required for file operations
using Leap;

/// <summary>
/// Gathers comprehensive information about the Leap Motion Controller and saves it to a text file.
///
/// HOW TO USE:
/// 1.  Ensure you have the Ultraleap Unity Plugin (SDK) in your project.
/// 2.  Create a new GameObject in your scene (e.g., "LeapDataManager").
/// 3.  Attach this script to the GameObject.
/// 4.  (Optional) Change the Filename and the Save Key in the Inspector.
/// 5.  Run the scene and press the Save Key (default 'S') to save the data.
/// 6.  The file path will be logged to the Unity Console.
/// </summary>
public class LeapMotionDataCollector : MonoBehaviour
{
    [Header("Save Settings")]
    [Tooltip("The name of the file to save the data to. This will be saved in the persistent data path.")]
    public string filename = "LeapMotionLog.txt";


    private Controller leap_controller;
    private StringBuilder string_builder;

    void Start()
    {
        // It's important to create the controller to interface with the Leap Motion service.
        leap_controller = new Controller();
        string_builder = new StringBuilder();
        SaveDataToFile();
    }
    public void SaveDataToFile()
    {
        // First, gather the most up-to-date data.
        GatherDeviceData();

        // Determine the full path for the file. Application.persistentDataPath is a safe, writable location on all platforms.
        string path = Path.Combine(Application.persistentDataPath, filename);

        try
        {
            // Write the collected data string to the file. This will overwrite the file if it already exists.
            File.WriteAllText(path, string_builder.ToString());

            // Log a success message to the console with the file path for easy access.
            Debug.Log($"<color=lime>Leap Motion data saved to:</color>\n{path}");
        }
        catch (System.Exception e)
        {
            // Log any errors that occur during the file writing process.
            Debug.LogError($"Failed to save Leap Motion data. Error: {e.Message}");
        }
    }

    /// <summary>
    /// The core function that gathers all data and builds a string.
    /// </summary>
    private void GatherDeviceData()
    {
        // Clear previous data
        string_builder.Clear();

        // --- Software & SDK Information ---
        string_builder.AppendLine("--- Leap Motion & Environment Info ---");
        string_builder.AppendLine($"Report Generated: {System.DateTime.Now}");
        string_builder.AppendLine($"Unity Version: {Application.unityVersion}");
        string_builder.AppendLine($"Operating System: {SystemInfo.operatingSystem}");
        string_builder.AppendLine();

        // --- Service Information ---
        string_builder.AppendLine("--- Service Info ---");
        if (leap_controller.IsServiceConnected)
        {
            string_builder.AppendLine("Service Status: Connected");
        }
        else
        {
            string_builder.AppendLine("Service Status: Disconnected");
        }
        string_builder.AppendLine();


        // --- Hardware & Device Information ---
        string_builder.AppendLine("--- Hardware Info ---");
        if (!leap_controller.IsConnected)
        {
            string_builder.AppendLine("Device Status: Disconnected");
        }
        else
        {
            string_builder.AppendLine("Device Status: Connected");

            DeviceList devices = leap_controller.Devices;
            if (devices.Count > 0)
            {
                Device device = devices[0]; // Get the first connected device

                string_builder.AppendLine($"Device Serial: {device.SerialNumber}");

                // Distinguish between Leap Motion Controller types
                string deviceTypeString = "Unknown";
                switch (device.Type)
                {
                    case Device.DeviceType.TYPE_PERIPHERAL:
                        deviceTypeString = "Leap Motion Controller (Original)";
                        break;
                    case Device.DeviceType.TYPE_LMC2:
                        deviceTypeString = "Leap Motion Controller 2";
                        break;
                    case Device.DeviceType.TYPE_SIR170:
                        deviceTypeString = "Stereo IR 170 (SIR170)";
                        break;
                }
                string_builder.AppendLine($"Device Type: {deviceTypeString}");


                string_builder.AppendLine($"Is Streaming: {device.IsStreaming}");

                // --- Tracking & Policy Information ---
                string_builder.AppendLine("\n--- Tracking Policies ---");
                string_builder.AppendLine($"HMD Optimized: {GetPolicyStatus(Controller.PolicyFlag.POLICY_OPTIMIZE_HMD)}");
                string_builder.AppendLine($"Allow Background Apps: {GetPolicyStatus(Controller.PolicyFlag.POLICY_BACKGROUND_FRAMES)}");
                string_builder.AppendLine($"Images Enabled: {GetPolicyStatus(Controller.PolicyFlag.POLICY_IMAGES)}");
            }
            else
            {
                string_builder.AppendLine("Device Status: Connected, but no device found in list.");
            }
        }
    }

    private string GetPolicyStatus(Controller.PolicyFlag flag)
    {
        return leap_controller.IsPolicySet(flag) ? "Enabled" : "Disabled";
    }

    void OnDestroy()
    {
        // Clean up the controller instance when the object is destroyed.
        if (leap_controller != null)
        {
            leap_controller.Dispose();
            leap_controller = null;
        }
    }
}


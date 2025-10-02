using UnityEngine;
using System.Diagnostics;
using System.IO;

/// <summary>
/// Executes a Python script to analyze full hand pose recording sessions when the Unity application quits.
///
/// HOW TO USE:
/// 1.  Ensure "GroundTruthRecorder.cs" is in your project and configured to generate session files.
/// 2.  Ensure you have Python and the numpy library installed and accessible from your system's PATH.
/// 3.  Place your "visualize_error.py" script inside your project's persistent data path.
///     (You can find this path logged in the Unity Console when you run the scene).
/// 4.  Attach this script to a manager GameObject in your scene.
/// 5.  When you close the application, this script will find the session files and run the full Python analysis on them.
///     Check the Unity Editor log file for output after the application has closed.
/// </summary>
public class RunPoseVisualizerOnQuit : MonoBehaviour
{
    private const string PYTHON_SCRIPT_NAME = "visualize_error.py";
    private const string GROUND_TRUTH_FILENAME = "GroundTruth_Session.json";
    private const string LEAP_DATA_FILENAME = "LeapData_Session.json";

    void OnApplicationQuit()
    {
        UnityEngine.Debug.Log("Application quitting. Attempting to run full session analysis script...");

        string dataPath = Application.persistentDataPath;
        string pythonScriptPath = Path.Combine(dataPath, PYTHON_SCRIPT_NAME);
        string groundTruthFilePath = Path.Combine(dataPath, GROUND_TRUTH_FILENAME);
        string leapDataFilePath = Path.Combine(dataPath, LEAP_DATA_FILENAME);
        string outputDirectory = Path.Combine(dataPath, "ErrorAnalysis_Output");

        if (!File.Exists(pythonScriptPath))
        {
            UnityEngine.Debug.LogError($"Python script not found at '{pythonScriptPath}'. Please place the script there.");
            return;
        }

        if (!File.Exists(groundTruthFilePath) || !File.Exists(leapDataFilePath))
        {
            UnityEngine.Debug.LogWarning("Session data files not found. Skipping Python script execution.");
            return;
        }

        // Ensure the output directory exists
        Directory.CreateDirectory(outputDirectory);

        // Try to execute python3, if that fails, try python (for different system setups)
        if (!ExecutePythonScript(pythonScriptPath, groundTruthFilePath, leapDataFilePath, outputDirectory, "python3"))
        {
            UnityEngine.Debug.Log("Failed to run with 'python3', trying 'python'...");
            ExecutePythonScript(pythonScriptPath, groundTruthFilePath, leapDataFilePath, outputDirectory, "python");
        }
    }

    private bool ExecutePythonScript(string script, string gtFile, string leapFile, string outDir, string pythonExecutable)
    {
        var start = new ProcessStartInfo
        {
            FileName = "C:\\Users\\Chrobot\\anaconda3\\python.exe",
            // Pass the script path and file paths as arguments. Use quotes to handle spaces in paths.
            Arguments = $"\"{script}\" \"{gtFile}\" \"{leapFile}\" \"{outDir}\"",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        try
        {
            using (Process process = Process.Start(start))
            {
                // Synchronously wait for the process to exit.
                process.WaitForExit();

                string result = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();

                if (process.ExitCode == 0)
                {
                    UnityEngine.Debug.Log("Python script executed successfully:\n" + result);
                    return true;
                }
                else
                {
                    UnityEngine.Debug.LogError($"Python script execution failed with exit code {process.ExitCode}:\n{error}");
                    return false;
                }
            }
        }
        catch (System.Exception e)
        {
            // This will catch errors like "python" not being found in the system PATH.
            UnityEngine.Debug.LogError($"An exception occurred while trying to run the Python script with '{pythonExecutable}':\n{e.Message}");
            return false;
        }
    }
}


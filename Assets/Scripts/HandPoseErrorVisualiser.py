import json
import os
import argparse
import numpy as np

# --- Helper Functions for 3D Geometry ---

def get_rotation_matrix(v_from, v_to):
    """Calculates the rotation matrix that aligns v_from with v_to."""
    v_from_norm = np.linalg.norm(v_from)
    v_to_norm = np.linalg.norm(v_to)
    if v_from_norm == 0 or v_to_norm == 0:
        return np.identity(3)
    v_from = v_from / v_from_norm
    v_to = v_to / v_to_norm
    
    cross_prod = np.cross(v_from, v_to)
    dot_prod = np.dot(v_from, v_to)
    
    if abs(dot_prod + 1.0) < 1e-6:
        # Vector are opposite
        return -np.identity(3)
    if abs(dot_prod - 1.0) < 1e-6:
        # Vectors are same
        return np.identity(3)

    skew_symmetric = np.array([
        [0, -cross_prod[2], cross_prod[1]],
        [cross_prod[2], 0, -cross_prod[0]],
        [-cross_prod[1], cross_prod[0], 0]
    ])
    
    # Using Rodrigues' rotation formula
    rotation_matrix = np.identity(3) + skew_symmetric + \
                      np.dot(skew_symmetric, skew_symmetric) * ((1 - dot_prod) / (np.linalg.norm(cross_prod)**2))
                      
    return rotation_matrix

def create_arrow_mesh(start_point, end_point, shaft_radius=0.002, head_radius=0.005, head_length_ratio=0.2):
    """Generates vertices and faces for a 3D arrow."""
    start_point, end_point = np.array(start_point), np.array(end_point)
    direction = end_point - start_point
    length = np.linalg.norm(direction)
    
    if length < 1e-6:
        return [], []

    head_length = min(length * head_length_ratio, 0.01) # Cap head length to avoid overly large heads on small vectors
    shaft_length = length - head_length
    
    if shaft_length < 0: # Handle cases where the vector is too small for a separate head
        shaft_length = length
        head_length = 0
    
    # --- Generate vertices for a template arrow along Z-axis ---
    segments = 12
    vertices = []
    
    # Shaft cylinder
    for i in range(segments):
        angle = 2 * np.pi * i / segments
        # Bottom ring
        vertices.append([shaft_radius * np.cos(angle), shaft_radius * np.sin(angle), 0])
        # Top ring
        vertices.append([shaft_radius * np.cos(angle), shaft_radius * np.sin(angle), shaft_length])
        
    # Head cone (if it has length)
    if head_length > 0:
        for i in range(segments):
            angle = 2 * np.pi * i / segments
            vertices.append([head_radius * np.cos(angle), head_radius * np.sin(angle), shaft_length])
        vertices.append([0, 0, length]) # Cone tip

    # --- Generate faces for the template arrow ---
    faces = []
    # Shaft faces
    for i in range(segments):
        v1 = i * 2
        v2 = ((i + 1) % segments) * 2
        # OBJ indices are 1-based, so we add 1 when creating the face list
        faces.append([v1 + 1, v2 + 1, v2 + 2, v1 + 2])
        
    # Head faces (if they exist)
    if head_length > 0:
        cone_tip_idx = len(vertices)
        cone_base_start_idx = segments * 2
        for i in range(segments):
            v1 = cone_base_start_idx + i
            v2 = cone_base_start_idx + ((i + 1) % segments)
            faces.append([v1 + 1, v2 + 1, cone_tip_idx])

    # --- Rotate and translate vertices ---
    rotation = get_rotation_matrix(np.array([0, 0, 1]), direction)
    rotated_vertices = np.dot(vertices, rotation.T)
    translated_vertices = rotated_vertices + start_point
    
    return translated_vertices.tolist(), faces

def create_sphere_mesh(center, radius=0.003, resolution=4):
    """Generates vertices and faces for an icosphere."""
    t = (1.0 + 5.0**0.5) / 2.0
    verts = [
        [-1, t, 0], [1, t, 0], [-1, -t, 0], [1, -t, 0],
        [0, -1, t], [0, 1, t], [0, -1, -t], [0, 1, -t],
        [t, 0, -1], [t, 0, 1], [-t, 0, -1], [-t, 0, 1]
    ]
    faces = [
        [0, 11, 5], [0, 5, 1], [0, 1, 7], [0, 7, 10], [0, 10, 11],
        [1, 5, 9], [5, 11, 4], [11, 10, 2], [10, 7, 6], [7, 1, 8],
        [3, 9, 4], [3, 4, 2], [3, 2, 6], [3, 6, 8], [3, 8, 9],
        [4, 9, 5], [2, 4, 11], [6, 2, 10], [8, 6, 7], [9, 8, 1]
    ]
    
    verts = np.array(verts) / np.linalg.norm(verts[0]) * radius
    verts += np.array(center)
    
    # OBJ faces are 1-based
    faces = (np.array(faces) + 1).tolist()
    return verts.tolist(), faces

# --- Data Parsing Functions ---
def parse_single_pose(data):
    """Parses a single hand pose data structure (used for both GT and Leap)."""
    pose = {}
    pose['wrist'] = data['wristPosition']
    for finger_name, finger_data in data.items():
        if isinstance(finger_data, dict) and 'mcpPosition' in finger_data:
            pose[f'{finger_name}_mcp'] = finger_data['mcpPosition']
            pose[f'{finger_name}_pip'] = finger_data['pipPosition']
            if 'dipPosition' in finger_data and (finger_data['dipPosition']['x'] != 0.0 or finger_data['dipPosition']['y'] != 0.0 or finger_data['dipPosition']['z'] != 0.0):
                 pose[f'{finger_name}_dip'] = finger_data['dipPosition']
            pose[f'{finger_name}_tip'] = finger_data['tipPosition']
    return pose

# --- Main Logic ---
def generate_mtl_file(output_dir, num_colors=10):
    """Generates the .mtl file with a color gradient."""
    mtl_filename = os.path.join(output_dir, "error_materials.mtl")
    with open(mtl_filename, 'w') as f:
        f.write("# Material definitions for error visualization\n")
        f.write("newmtl GroundTruth_Material\nKd 0.0 1.0 0.0\n\n") # Green
        f.write("newmtl Leap_Material\nKd 1.0 1.0 0.0\n\n") # Yellow
        for i in range(num_colors):
            ratio = i / (num_colors - 1) # Blue (low) to Red (high)
            f.write(f"newmtl Error_Color_{i}\nKd {ratio:.4f} 0.0 {1-ratio:.4f}\n\n")
    return os.path.basename(mtl_filename)

def get_color_index(magnitude, min_mag, max_mag, num_colors=10):
    """Maps an error magnitude to a color index."""
    if max_mag - min_mag < 1e-6: return 0
    ratio = (magnitude - min_mag) / (max_mag - min_mag)
    index = int(ratio * (num_colors - 1))
    return max(0, min(num_colors - 1, index))

if __name__ == '__main__':
    parser = argparse.ArgumentParser(description="Analyzes a full session of hand tracking data, visualizing all error vectors for each joint.")
    parser.add_argument("ground_truth_file", help="Path to the JSON file with all ground truth poses.")
    parser.add_argument("leap_data_file", help="Path to the JSON file with all Leap Motion frames.")
    parser.add_argument("output_dir", help="Directory to save the output .obj, .mtl, and statistics files.")
    args = parser.parse_args()

    # --- Load and Parse Data ---
    try:
        with open(args.ground_truth_file, 'r') as f: gt_data = json.load(f)
        with open(args.leap_data_file, 'r') as f: leap_data = json.load(f)
        
        gt_poses_list = gt_data.get('poses', [])
        leap_frames_list = leap_data.get('frames', [])

        if not gt_poses_list or not leap_frames_list:
            print("Error: Input files are missing 'poses' or 'frames' lists, or are empty.")
            exit()
            
    except Exception as e:
        print(f"An error occurred while reading files: {e}")
        exit()

    # --- Match frames by timestamp and collect data ---
    leap_frames_by_ts = {frame['recordingTimestamp']: frame for frame in leap_frames_list}
    
    all_errors = {}
    all_gt_positions = {}
    all_lp_positions = {}
    
    # Prepare list for CSV export
    csv_data_rows = ["timestamp,joint,error_x,error_y,error_z,magnitude"]
    
    for gt_pose in gt_poses_list:
        ts = gt_pose['recordingTimestamp']
        if ts in leap_frames_by_ts:
            leap_frame = leap_frames_by_ts[ts]
            if not leap_frame.get('hands'): continue
            
            parsed_gt_pose = parse_single_pose(gt_pose)
            parsed_lp_pose = parse_single_pose(leap_frame['hands'][0])

            for joint, gt_pos_dict in parsed_gt_pose.items():
                if joint in parsed_lp_pose:
                    gt_pos = np.array(list(gt_pos_dict.values()))
                    lp_pos = np.array(list(parsed_lp_pose[joint].values()))
                    
                    error_vector = lp_pos - gt_pos
                    magnitude = np.linalg.norm(error_vector)
                    
                    # Store data for statistics and visualization
                    all_errors.setdefault(joint, []).append(error_vector)
                    all_gt_positions.setdefault(joint, []).append(gt_pos)
                    all_lp_positions.setdefault(joint, []).append(lp_pos)
                    
                    # Add a row to the CSV data
                    csv_data_rows.append(f"{ts},{joint},{error_vector[0]},{error_vector[1]},{error_vector[2]},{magnitude}")

    if not all_errors:
        print("No matching frames found. Ensure timestamps are consistent.")
        exit()

    # --- Generate Files ---
    os.makedirs(args.output_dir, exist_ok=True)
    mtl_filename = generate_mtl_file(args.output_dir)
    
    # --- Write Error Vectors to CSV ---
    csv_path = os.path.join(args.output_dir, "error_vectors_report.csv")
    try:
        with open(csv_path, 'w') as f:
            f.write("\n".join(csv_data_rows))
        print(f"Detailed error vectors saved to: {csv_path}")
    except Exception as e:
        print(f"Could not write CSV file. Error: {e}")

    # --- Calculate Statistics and Averages ---
    joint_stats = {}
    all_magnitudes = []
    for joint, errors_list in all_errors.items():
        magnitudes = np.linalg.norm(errors_list, axis=1)
        all_magnitudes.extend(magnitudes)
        joint_stats[joint] = {
            'mean_error_vector': np.mean(errors_list, axis=0),
            'mean_magnitude': np.mean(magnitudes),
            'std_dev_magnitude': np.std(magnitudes),
            'max_magnitude': np.max(magnitudes),
            'average_gt_pos': np.mean(all_gt_positions[joint], axis=0),
            'average_lp_pos': np.mean(all_lp_positions[joint], axis=0),
            'frame_count': len(magnitudes)
        }
    
    global_min_error, global_max_error = min(all_magnitudes), max(all_magnitudes)

    # Write statistics report
    report_path = os.path.join(args.output_dir, "statistics_report.txt")
    with open(report_path, 'w') as f:
        f.write(f"Hand Pose Tracking Error Report\n")
        f.write(f"Processed {joint_stats[next(iter(joint_stats))]['frame_count']} matched frames.\n")
        f.write(f"Global Error Range (meters): min={global_min_error:.5f}, max={global_max_error:.5f}\n\n")
        f.write("-" * 60 + "\n")
        f.write("{:<20} | {:>15} | {:>15} | {:>15}\n".format("Joint", "Mean Error (m)", "Std Dev (m)", "Max Error (m)"))
        f.write("-" * 60 + "\n")
        for joint, stats in sorted(joint_stats.items()):
            f.write("{:<20} | {:>15.5f} | {:>15.5f} | {:>15.5f}\n".format(
                joint, stats['mean_magnitude'], stats['std_dev_magnitude'], stats['max_magnitude']))

    print(f"Statistics report saved to: {report_path}")
    print(f"Generating {len(joint_stats)} OBJ files visualizing all error vectors...")

    for joint, stats in joint_stats.items():
        output_filename = os.path.join(args.output_dir, f"all_errors_{joint}.obj")
        
        avg_gt_pos = stats['average_gt_pos']
        avg_lp_pos = stats['average_lp_pos']
        
        with open(output_filename, 'w') as f:
            f.write(f"# All error vectors for joint: {joint}\n")
            f.write(f"# Mean Error: {stats['mean_magnitude']:.5f} m | Std Dev: {stats['std_dev_magnitude']:.5f} m | Max Error: {stats['max_magnitude']:.5f} m\n")
            f.write(f"mtllib {mtl_filename}\n\n")

            total_verts = 0

            # Write average Ground Truth Sphere for context
            f.write("g Average_GroundTruth_Sphere\nusemtl GroundTruth_Material\n")
            gt_sphere_verts, gt_sphere_faces = create_sphere_mesh(avg_gt_pos)
            for v in gt_sphere_verts: f.write(f"v {v[0]:.6f} {v[1]:.6f} {v[2]:.6f}\n")
            for face in gt_sphere_faces: f.write(f"f {face[0]+total_verts} {face[1]+total_verts} {face[2]+total_verts}\n")
            total_verts += len(gt_sphere_verts)
            
            # Write average Leap Motion Sphere for context
            f.write("\ng Average_Leap_Sphere\nusemtl Leap_Material\n")
            lp_sphere_verts, lp_sphere_faces = create_sphere_mesh(avg_lp_pos)
            for v in lp_sphere_verts: f.write(f"v {v[0]:.6f} {v[1]:.6f} {v[2]:.6f}\n")
            for face in lp_sphere_faces: f.write(f"f {face[0]+total_verts} {face[1]+total_verts} {face[2]+total_verts}\n")
            total_verts += len(lp_sphere_verts)
            
            # Write an arrow for every single frame's error vector
            f.write("\ng All_Error_Arrows\n")
            gt_positions_for_joint = all_gt_positions[joint]
            lp_positions_for_joint = all_lp_positions[joint]
            
            for i in range(len(gt_positions_for_joint)):
                gt_pos = gt_positions_for_joint[i]
                lp_pos = lp_positions_for_joint[i]
                
                magnitude = np.linalg.norm(lp_pos - gt_pos)
                
                color_idx = get_color_index(magnitude, global_min_error, global_max_error)
                arrow_verts, arrow_faces = create_arrow_mesh(gt_pos, lp_pos)

                if arrow_verts:
                    f.write(f"o Error_Arrow_Frame_{i}\n")
                    f.write(f"usemtl Error_Color_{color_idx}\n")
                    for v in arrow_verts: f.write(f"v {v[0]:.6f} {v[1]:.6f} {v[2]:.6f}\n")
                    for face in arrow_faces:
                        # Ensure the face indices are correct after adding new vertices
                        face_str = " ".join([str(vert_idx + total_verts) for vert_idx in face])
                        f.write(f"f {face_str}\n")
                    total_verts += len(arrow_verts)

    print("Done.")


extends Node3D

var report: Dictionary = {
	"test": "Independent Godot GL Compatibility import and graphical runtime",
	"engine": Engine.get_version_info(),
	"display_server": DisplayServer.get_name(),
	"rendering_method": RenderingServer.get_current_rendering_method(),
	"started_utc": Time.get_datetime_string_from_system(true),
	"headless_capture": false,
	"scene": {},
	"samples": [],
	"errors": [],
	"completed": false
}
var package_root: String

func _ready() -> void:
	package_root = ProjectSettings.globalize_path("res://").path_join("..").simplify_path()
	if DisplayServer.get_name() == "headless":
		report.errors.append("Graphical validation requires an actual rendering display server.")
		_finish(2)
		return
	var import_file := FileAccess.open("res://sample_imports.json", FileAccess.READ)
	if import_file == null:
		report.errors.append("sample_imports.json was not prepared.")
		_finish(3)
		return
	var imports: Dictionary = JSON.parse_string(import_file.get_as_text())
	report["source_scene_sha256"] = imports.get("scene_sha256", "")
	var scene_packed := load(imports.scene) as PackedScene
	if scene_packed == null:
		report.errors.append("The complete scene did not load as PackedScene.")
		_finish(4)
		return
	var scene_node := scene_packed.instantiate()
	add_child(scene_node)
	report.scene = _scene_stats(scene_node)
	report.scene["path"] = imports.scene
	for entry: Dictionary in imports.samples:
		var packed := load(entry.path) as PackedScene
		if packed == null:
			report.errors.append("Sample failed to load: " + str(entry.id))
			continue
		var sample := packed.instantiate()
		add_child(sample)
		var stats := _scene_stats(sample)
		stats["id"] = entry.id
		stats["path"] = entry.path
		stats["source_sha256"] = entry.get("sha256", "")
		report.samples.append(stats)
		sample.queue_free()
	_make_lighting()
	var camera := Camera3D.new()
	camera.name = "ValidationCamera"
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.size = 16.8
	camera.near = 0.05
	camera.far = 120.0
	add_child(camera)
	camera.position = Vector3(13, 11, 18)
	camera.look_at(Vector3(0, 1.6, 0), Vector3.UP)
	camera.current = true
	for frame in range(35):
		await get_tree().process_frame
	await RenderingServer.frame_post_draw
	var screenshot := get_viewport().get_texture().get_image()
	var output := package_root.path_join("previews/07_godot_runtime.png")
	var save_error := screenshot.save_png(output)
	report["screenshot"] = output
	report["screenshot_size"] = [screenshot.get_width(), screenshot.get_height()]
	report["screenshot_save_error"] = save_error
	report["runtime_frames_before_capture"] = 35
	report["camera"] = {"position": [13,11,18], "target": [0,1.6,0], "orthographic_size":16.8}
	if save_error != OK:
		report.errors.append("Runtime screenshot could not be saved.")
	if report.samples.size() != 10:
		report.errors.append("Expected ten representative sample models.")
	if int(report.scene.get("mesh_instances", 0)) == 0:
		report.errors.append("Complete scene contains no visible mesh instances.")
	report["completed"] = report.errors.is_empty()
	_finish(0 if report.completed else 5)

func _scene_stats(node: Node) -> Dictionary:
	var meshes: Array[MeshInstance3D] = []
	_gather_meshes(node, meshes)
	var materials: Dictionary = {}
	var triangles: int = 0
	var missing_material_surfaces: int = 0
	var combined_aabb := AABB()
	var first_bounds := true
	for instance in meshes:
		if instance.mesh == null:
			continue
		var world_bounds: AABB = instance.global_transform * instance.get_aabb()
		combined_aabb = world_bounds if first_bounds else combined_aabb.merge(world_bounds)
		first_bounds = false
		for surface in range(instance.mesh.get_surface_count()):
			var mat := instance.get_active_material(surface)
			if mat == null:
				missing_material_surfaces += 1
			else:
				materials[mat.resource_name] = true
			var arrays := instance.mesh.surface_get_arrays(surface)
			var indices: PackedInt32Array = arrays[Mesh.ARRAY_INDEX]
			if not indices.is_empty():
				triangles += int(indices.size() / 3)
			else:
				var vertices: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
				triangles += int(vertices.size() / 3)
	if missing_material_surfaces > 0:
		report.errors.append(str(node.name) + ": missing material surfaces = " + str(missing_material_surfaces))
	return {
		"root_name": str(node.name),
		"mesh_instances": meshes.size(),
		"triangles": triangles,
		"material_names": materials.keys(),
		"missing_material_surfaces": missing_material_surfaces,
		"bounds_position_metres": [combined_aabb.position.x, combined_aabb.position.y, combined_aabb.position.z],
		"bounds_size_metres": [combined_aabb.size.x, combined_aabb.size.y, combined_aabb.size.z]
	}

func _gather_meshes(node: Node, result: Array[MeshInstance3D]) -> void:
	if node is MeshInstance3D:
		result.append(node as MeshInstance3D)
	for child in node.get_children():
		_gather_meshes(child, result)

func _make_lighting() -> void:
	var world := WorldEnvironment.new()
	var environment := Environment.new()
	environment.background_mode = Environment.BG_COLOR
	environment.background_color = Color("d8ded8")
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	environment.ambient_light_color = Color("dce9e9")
	environment.ambient_light_energy = 0.40
	environment.tonemap_mode = Environment.TONE_MAPPER_ACES
	world.environment = environment
	add_child(world)
	var sun := DirectionalLight3D.new()
	sun.name = "ValidationSun"
	sun.light_color = Color("fff0d5")
	sun.light_energy = 0.75
	sun.shadow_enabled = true
	sun.rotation_degrees = Vector3(-48,-32,0)
	add_child(sun)
	var fill := DirectionalLight3D.new()
	fill.name = "ValidationFill"
	fill.light_color = Color("d5e4ed")
	fill.light_energy = 0.20
	fill.rotation_degrees = Vector3(-30,140,0)
	add_child(fill)

func _finish(exit_code: int) -> void:
	report["finished_utc"] = Time.get_datetime_string_from_system(true)
	var output := FileAccess.open(package_root.path_join("qa/godot_validation.json"), FileAccess.WRITE)
	if output != null:
		output.store_string(JSON.stringify(report, "\t"))
	print("TEAHOUSE_GODOT_VALIDATION ", JSON.stringify(report))
	get_tree().quit(exit_code)

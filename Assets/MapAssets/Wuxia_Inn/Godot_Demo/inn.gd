extends Node3D

var walker := CharacterBody3D.new()
var eye := Camera3D.new()
var guide := Label.new()
var tour := false
var evidence := ""
var route: Array[Dictionary] = []
var reached: Array[Dictionary] = []
var trace: Array[Array] = []
var leg := 0
var ticks := 0
var leg_ticks := 0
var capture_pause := 0
var capture_pending := ""
var ceilings_hit := 0
var colliders := 0
var floor_height_max := 0.0
var failed := false

# Plan coordinates are (east, north, floor elevation) in metres.
func pos3(x: float, north: float, height: float) -> Vector3:
	return Vector3(x, height, -north)

func point(x: float, n: float, h: float, title: String = "", look_at_plan := Vector3.ZERO) -> void:
	route.append({"pos": pos3(x,n,h), "title": title, "look": look_at_plan})

func make_route() -> void:
	point(1.50,-4.78,0,"01_entrance",pos3(.96,1.3,1.95))
	point(1.50,-.58,0)
	point(-.64,-.50,0)
	point(-.64,.62,0)
	point(3.75,.62,1.66)
	point(3.75,2.12,1.66,"02_turn",pos3(-2.2,2.12,4.2))
	point(-.87,2.12,3.32,"03_gallery",pos3(-1.12,-3.8,4.8))
	point(-1.15,2.54,3.32)
	point(-3.45,2.54,3.32,"04_dorm",pos3(-5.0,3.55,4.0))
	point(-1.13,2.54,3.32)
	point(-1.13,-2.49,3.32)
	point(-3.53,-2.49,3.32,"05_guest",pos3(-4.95,-3.75,4.16))
	point(-1.13,-2.49,3.32)
	point(-1.13,2.12,3.32)
	point(3.75,2.12,1.66)
	point(3.75,.62,1.66)
	point(-.65,.62,0)
	point(-.65,-.48,0)
	point(1.93,-.48,0)
	point(2.18,-.89,0)
	point(4.37,-.64,0,"06_counter",pos3(3.72,-2.80,.98))
	point(2.05,-.88,0)
	point(1.84,-.52,0)
	point(-.68,-.51,0)
	point(-1.48,.83,0)
	point(-1.48,4.15,0,"07_kitchen",pos3(-4.60,4.58,1.0))
	point(-1.48,5.88,0)
	point(.14,7.08,0,"08_well",pos3(1.42,7.58,.96))

func add_body(shape: Shape3D, pose: Transform3D) -> void:
	var body := StaticBody3D.new()
	var collision := CollisionShape3D.new()
	collision.shape = shape
	body.add_child(collision)
	add_child(body)
	body.global_transform = pose
	colliders += 1

func solid_box(size: Vector3, pose: Transform3D) -> void:
	var shape := BoxShape3D.new()
	shape.size = size
	add_body(shape,pose)

func ramp(o: MeshInstance3D) -> void:
	var rise := 1.66
	var run := 3.0
	var angle := atan2(rise,run)
	var orient := Basis(Vector3.BACK,angle)
	var normal := orient.y
	var length := Vector2(run,rise).length()
	var center := Vector3(1.20,rise*.5,0)
	var basis := o.global_transform
	solid_box(Vector3(length,.08,1.34),basis * Transform3D(orient,center-normal*.04))
	solid_box(Vector3(.30,.10,1.34),basis * Transform3D(Basis.IDENTITY,Vector3(2.85,1.61,0)))
	for side in [-1.0,1.0]:
		var rail := Vector3(1.5,1.39,side*.625)
		solid_box(Vector3(length,.82,.077),basis * Transform3D(orient,rail))

func build_collision() -> void:
	for node in $Building.find_children("*","MeshInstance3D",true,false):
		var o := node as MeshInstance3D
		if o.name.begins_with("StairFlight"):
			ramp(o)
			continue
		if str(o.name).begins_with("StonePaving") or str(o.name).begins_with("PlankFloor") or str(o.name).begins_with("Landing") and not str(o.name).begins_with("LandingGuard") or str(o.name).begins_with("Porch"):
			var bounds := o.get_aabb()
			var t := o.global_transform
			solid_box(bounds.size*t.basis.get_scale().abs(), Transform3D(t.basis.orthonormalized(),t*bounds.get_center()))
			continue
		var shape := ConcavePolygonShape3D.new()
		# Bake non-uniform module scales before making static shapes.
		shape.set_faces(o.global_transform * o.mesh.get_faces())
		shape.backface_collision = true
		add_body(shape,Transform3D.IDENTITY)
		get_child(-1).name = "Body_"+str(o.name)
	# A short street apron gives an outside starting area.
	solid_box(Vector3(15,.25,3),Transform3D(Basis.IDENTITY,Vector3(0,-.125,8.1)))
	var apron := MeshInstance3D.new()
	var block := BoxMesh.new()
	block.size = Vector3(15,.25,3)
	var paving := StandardMaterial3D.new()
	paving.albedo_color = Color("#b9ae98")
	block.material = paving
	apron.mesh = block
	apron.position = Vector3(0,-.127,8.1)
	add_child(apron)

func lighting() -> void:
	var environment := WorldEnvironment.new()
	var sky := Environment.new()
	sky.background_mode = Environment.BG_COLOR
	sky.background_color = Color("#a2b3b5")
	sky.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	sky.ambient_light_color = Color("#ffedd7")
	sky.ambient_light_energy = .83
	environment.environment = sky
	add_child(environment)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-55,-28,0)
	sun.light_energy = 1.05
	sun.shadow_enabled = true
	add_child(sun)
	for p in [pos3(.5,-2.4,4.6),pos3(3.2,1.3,4.7),pos3(-4,-2,5.9),pos3(-4,2.3,5.9),pos3(-1.1,4.2,2.5)]:
		var lamp := OmniLight3D.new()
		lamp.light_color = Color("#ffdfb7")
		lamp.light_energy = 1.3
		lamp.omni_range = 5.0
		lamp.position = p
		add_child(lamp)

func _ready() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--evidence="):
			evidence = arg.trim_prefix("--evidence=")
			tour = true
	build_collision()
	lighting()
	make_route()
	var capsule := CapsuleShape3D.new()
	capsule.height = 1.78
	capsule.radius = .28
	var collision := CollisionShape3D.new()
	collision.shape = capsule
	collision.position.y = .89
	walker.add_child(collision)
	walker.floor_snap_length = .23
	walker.floor_max_angle = deg_to_rad(40)
	walker.floor_constant_speed = true
	add_child(walker)
	walker.position = pos3(1.5,-6.12,.015)
	walker.add_child(eye)
	eye.position.y = 1.65
	eye.fov = 75
	eye.current = true
	var overlay := CanvasLayer.new()
	add_child(overlay)
	overlay.add_child(guide)
	guide.position = Vector2(17,13)
	guide.add_theme_color_override("font_shadow_color", Color.BLACK)
	guide.add_theme_constant_override("shadow_offset_x",1)
	guide.add_theme_constant_override("shadow_offset_y",1)
	guide.text = "WASD  Move     Mouse  Look     Esc  Release     F6  Guided walk"
	guide.visible = evidence.is_empty()
	if not evidence.is_empty():
		DirAccess.make_dir_recursive_absolute(evidence)
	else:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED

func _unhandled_input(ev: InputEvent) -> void:
	if ev is InputEventKey and ev.pressed and not ev.echo:
		if ev.keycode == KEY_ESCAPE: Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
		if ev.keycode == KEY_F6 and evidence.is_empty():
			tour = true
			leg = 0
			leg_ticks = 0
			walker.position = pos3(1.5,-6.12,.015)
			walker.velocity = Vector3.ZERO
			guide.text = "Guided walk"
	if ev is InputEventMouseButton and ev.pressed:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	if ev is InputEventMouseMotion and not tour and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		walker.rotate_y(-ev.relative.x*.0026)
		eye.rotation.x = clampf(eye.rotation.x-ev.relative.y*.0026,-1.25,1.25)

func finish_walk(ok: bool, message: String) -> void:
	if not evidence.is_empty():
		var report := {"passed":ok,"message":message,"engine":Engine.get_version_info().string,"display":DisplayServer.get_name(),"capsule_height_m":1.78,"capsule_radius_m":.28,"eye_m":1.65,"physics_ticks":ticks,"colliders":colliders,"ceiling_contacts":ceilings_hit,"max_feet_height_m":floor_height_max,"waypoints":reached,"trace_x_height_z":trace}
		var file := FileAccess.open(evidence.path_join("walk.json"),FileAccess.WRITE)
		file.store_string(JSON.stringify(report,"  "))
		file.close()
		print("QIQIAO_WALK ",message," reached ",leg,"/",route.size())
		get_tree().quit(0 if ok else 1)
	tour = false
	guide.text = message+"    WASD  Move     F6  Replay"

func _physics_process(delta: float) -> void:
	ticks += 1
	var direction := Vector3.ZERO
	if tour:
		if capture_pause > 0:
			capture_pause -= 1
			if capture_pause == 0 and not evidence.is_empty() and DisplayServer.get_name() != "headless":
				var img := get_viewport().get_texture().get_image()
				var err := img.save_png(evidence.path_join(capture_pending+".png"))
				if err != OK:
					finish_walk(false,"Screenshot error")
			return
		if leg == route.size():
			finish_walk(ceilings_hit == 0,"Walk completed")
			return
		var target: Vector3 = route[leg].pos
		var diff := target-walker.position
		diff.y = 0
		leg_ticks += 1
		if leg_ticks > 420:
			finish_walk(false,"Blocked at waypoint "+str(leg)+" feet "+str(walker.position))
			return
		if diff.length() < .06 and abs(walker.position.y-target.y)<.115:
			var title: String = route[leg].title
			reached.append({"index":leg,"name":title,"feet":[walker.position.x,walker.position.y,walker.position.z],"tick":ticks})
			if not title.is_empty():
				eye.look_at(route[leg].look)
				capture_pending = title
				capture_pause = 9 if not evidence.is_empty() else 56
				guide.text = title.substr(3).capitalize()
			leg += 1
			leg_ticks = 0
			return
		direction = diff.normalized()
		if diff.length()>.13:
			eye.look_at(eye.global_position+direction+Vector3(0,.02,0))
	else:
		var motion := Vector3(float(Input.is_physical_key_pressed(KEY_D))-float(Input.is_physical_key_pressed(KEY_A)),0,float(Input.is_physical_key_pressed(KEY_S))-float(Input.is_physical_key_pressed(KEY_W)))
		var forward := -eye.global_basis.z
		forward.y = 0
		forward = forward.normalized()
		direction = (forward.cross(Vector3.UP)*motion.x-forward*motion.z).normalized()
	walker.velocity.x = direction.x*2.85
	walker.velocity.z = direction.z*2.85
	walker.velocity.y = minf(0,walker.velocity.y)-14.0*delta
	walker.move_and_slide()
	if walker.is_on_ceiling():
		ceilings_hit += 1
		for i in walker.get_slide_collision_count():
			var hit := walker.get_slide_collision(i)
			print("CONTACT ",leg," ",walker.position," ",hit.get_normal()," ",hit.get_collider().name)
	floor_height_max = maxf(floor_height_max,walker.position.y)
	if tour and ticks%6==0:trace.append([snappedf(walker.position.x,.001),snappedf(walker.position.y,.001),snappedf(walker.position.z,.001)])





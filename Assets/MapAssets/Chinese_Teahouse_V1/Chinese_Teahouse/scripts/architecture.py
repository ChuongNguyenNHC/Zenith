"""Original Jiangnan teahouse architecture, 20 independent modular assets.

Units are metres. Walls run along X and face -Y. A16's local eave is
y=-2.6, local ridge y=0, so put its origin at ridge-height minus 1.30.
A17 is a closed square hip corner: outer eaves lie on x=0 and y=0;
the inner uphill corner is (2.6,2.6,1.3). Rotate about Z for each corner.
Its origin is deliberately the outside corner installation anchor.
"""
from shared import *
from math import pi, sin, cos, atan2, sqrt


def _box(n, p, s, m='wood', b=.012):
    return cube(n, p, s, m, bevel=b)


def _ring_wall(name, width=2.8, height=3.0, depth=.18, radius=1.18, cz=1.225):
    # Solid watertight masonry around a real circular opening. Include each
    # rectangle-corner angle so the outer silhouette remains rectangular.
    angles = [i * 2*pi/48 for i in range(48)]
    for x in (-width/2, width/2):
        for z in (-cz, height-cz):
            a = atan2(z, x) % (2*pi)
            if all(abs(a-b)>1e-6 for b in angles):
                angles.append(a)
    angles.sort()
    outer=[]
    inner=[]
    for a in angles:
        dx,dz=cos(a),sin(a)
        ds=[]
        if abs(dx)>1e-9: ds.append((width/2)/abs(dx))
        if dz>1e-9: ds.append((height-cz)/dz)
        if dz<-1e-9: ds.append(-cz/dz)
        d=min(ds)
        outer.append((dx*d, cz+dz*d))
        inner.append((dx*radius, cz+dz*radius))
    verts=[]
    for yy in (-depth/2,depth/2):
        verts.extend((x,yy,z) for x,z in outer)
        verts.extend((x,yy,z) for x,z in inner)
    n=len(angles)
    faces=[]
    for i in range(n):
        j=(i+1)%n
        faces.extend([(i,j,n+j,n+i),
                      (2*n+i,3*n+i,3*n+j,2*n+j),
                      (i,2*n+i,2*n+j,j),
                      (n+i,n+j,3*n+j,3*n+i)])
    mesh(name,verts,faces,'plaster')


def _roof_z(t):
    # t is distance uphill from eave, 0..2.6. A restrained easing of the
    # bottom course is characteristic of a small domestic tiled roof.
    return .06 + 1.24*(t/2.6)**1.12


def _roof_panel():
    n=8
    verts=[]
    for dz in (0,-.095):
        for i in range(n+1):
            t=2.6*i/n
            for x in (-1,1): verts.append((x,t-2.6,_roof_z(t)+dz))
    k=2*(n+1)
    faces=[]
    for i in range(n):
        a=2*i
        faces.extend([(a,a+1,a+3,a+2),
                      (k+a,k+a+2,k+a+3,k+a+1),
                      (a,a+2,k+a+2,k+a),
                      (a+1,k+a+1,k+a+3,a+3)])
    faces.extend([(0,k,k+1,1),(2*n,2*n+1,k+2*n+1,k+2*n)])
    mesh('Continuous closed curved roof bed',verts,faces,'tile')


def _barrel_tile(name, centre, begin, end, radius=.066, axis='Y'):
    # Six-sided half-cylinder tile, capped at both ends, with an actual
    # arched cross section. All sections follow the domestic roof curve.
    verts=[]
    for t in (begin,end):
        for j in range(6):
            a=j*pi/5
            across=centre+radius*cos(a)
            z=_roof_z(t)+.012+radius*sin(a)
            verts.append((across,t-2.6,z) if axis=='Y' else (t,across,z))
    faces=[tuple(range(5,-1,-1)),tuple(range(6,12))]
    for j in range(6):
        k=(j+1)%6
        faces.append((j,k,6+k,6+j))
    return mesh(name,verts,faces,'tile')


def _hip_panel():
    n=10
    verts=[]
    for j in range(n+1):
        for i in range(n+1):
            x,y=2.6*i/n,2.6*j/n
            verts.append((x,y,_roof_z(min(x,y))))
    # Triangulate along the hip on cells crossed by the diagonal.
    faces=[]
    for j in range(n):
        for i in range(n):
            a=j*(n+1)+i
            faces.extend([(a,a+1,a+n+2),(a,a+n+2,a+n+1)])
    perimeter=list(range(n+1))
    perimeter += [j*(n+1)+n for j in range(1,n+1)]
    perimeter += [n*(n+1)+i for i in range(n-1,-1,-1)]
    perimeter += [j*(n+1) for j in range(n-1,0,-1)]
    bot=[]
    for idx in perimeter:
        x,y,z=verts[idx]
        bot.append(len(verts)); verts.append((x,y,z-.095))
    for i in range(len(perimeter)):
        j=(i+1)%len(perimeter)
        faces.append((perimeter[i],bot[i],bot[j],perimeter[j]))
    # Back is also a curved hip, not a non-planar ngon or an open shell.
    off=len(verts)
    verts.extend((x,y,z-.095) for x,y,z in verts[:(n+1)**2])
    for j in range(n):
        for i in range(n):
            a=j*(n+1)+i
            faces.extend([(off+a+n+2,off+a+1,off+a),
                          (off+a+n+1,off+a+n+2,off+a)])
    # The perimeter side duplicates are merged by the shared QA cleanup.
    mesh('Closed hipped corner roof substrate',verts,faces,'tile')
    # Tile channels occupy both triangular slopes and meet a hip cap.
    for col in range(12):
        c=.12+col*.215
        end=max(.035,c-.09)
        for region in (0,1):
            for course in range(6):
                begin=course*2.6/6+.004
                stop=min((course+1)*2.6/6-.004,end)
                if stop-begin<.012: continue
                verts=[]
                for t in (begin,stop):
                    for j in range(6):
                        a=j*pi/5
                        across=c+.055*cos(a)
                        z=_roof_z(t)+.014+.055*sin(a)
                        verts.append((across,t,z) if region==0 else (t,across,z))
                faces=[tuple(range(5,-1,-1)),tuple(range(6,12))]
                faces += [(j,(j+1)%6,6+(j+1)%6,6+j) for j in range(6)]
                mesh('Corner tile channel %02d %d course %d'%(col,region,course),verts,faces,'tile')
    # Short capped hip sections give a readable diagonal seam.
    for k in range(8):
        a=2.6*k/8; b=2.6*(k+1)/8
        beam('Hip ridge cap %02d'%k,(a,a,_roof_z(a)+.085),
             (b,b,_roof_z(b)+.085),.12,'stone')


def _railing_section(prefix, a, b, add_start=True, add_end=True):
    ax,ay=a; bx,by=b
    if add_start:
        _box(prefix+' post A',(ax,ay,.54),(.105,.105,1.08),'darkwood')
        _box(prefix+' post cap A',(ax,ay,1.095),(.14,.14,.06),'wood')
    if add_end:
        _box(prefix+' post B',(bx,by,.54),(.105,.105,1.08),'darkwood')
        _box(prefix+' post cap B',(bx,by,1.095),(.14,.14,.06),'wood')
    for z,w in ((.18,.075),(.94,.095)):
        beam(prefix+' horizontal rail', (ax,ay,z),(bx,by,z),w,'wood')
    dist=sqrt((bx-ax)**2+(by-ay)**2)
    count=max(2,int(dist/.25))
    for i in range(1,count):
        t=i/count; x=ax+(bx-ax)*t; y=ay+(by-ay)*t
        _box(prefix+' upright %02d'%i,(x,y,.55),(.043,.043,.71),'darkwood',.004)


def build():
    asset('A01','Solid Wall','实墙','Architecture')
    _box('Warm lime plaster wall',(0,0,1.67),(2,.18,2.66),'plaster')
    _box('Raised stone wall footing',(0,0,.17),(2,.22,.34),'stone')
    for x in (-.94,.94): _box('Timber upright',(x,-.025,1.67),(.12,.22,2.66),'darkwood')
    # Fit rails between the stiles and recess their face by 10mm.  Equal
    # depths previously overlaid wood and darkwood on the same front plane.
    for z in (.40,2.89): _box('Wall timber rail',(0,-.025,z),(1.78,.20,.12),'wood')

    asset('A02','Lattice Window Wall','格窗墙','Architecture')
    _box('Stone foundation',(0,0,.17),(2,.22,.34),'stone')
    _box('Plaster apron',(0,0,.55),(2,.18,.42),'plaster')
    _box('Plaster lintel',(0,0,2.84),(2,.18,.32),'plaster')
    # The .34m footing matches A08's upper stone cap.  Timber starts at its
    # support plane instead of entering the cap or sharing a front face
    # with the masonry skirt (the former source of depth-fighting strips).
    for x in (-.92,.92): _box('Window jamb',(x,0,1.67),(.16,.22,2.66),'darkwood')
    for z in (.81,2.61): _box('Window horizontal frame',(0,-.02,z),(1.78,.22,.12),'wood')
    for x in (-.82,.82): _box('Window side frame',(x,-.02,1.71),(.10,.20,1.8),'wood')
    for x in (-.56,-.28,0,.28,.56):
        _box('Open lattice vertical',(x,-.035,1.71),(.037,.065,1.70),'darkwood',.003)
    for z in (1.05,1.34,1.63,1.92,2.21,2.40):
        _box('Open lattice horizontal',(0,-.035,z),(1.56,.065,.037),'darkwood',.003)
    # Central framed lozenge, a Chinese geometric lattice motif.
    pts=[(0,-.077,1.43),(.27,-.077,1.70),(0,-.077,1.97),(-.27,-.077,1.70),(0,-.077,1.43)]
    for i in range(4): beam('Central diamond lattice',pts[i],pts[i+1],.032,'wood_light')
    _box('Projecting window sill',(0,-.045,.75),(1.92,.31,.09),'stone')

    asset('A03','Entrance Door Frame','入口门框','Architecture')
    for x in (-.91,.91):
        _box('Door frame upright',(x,0,1.62),(.18,.25,2.76),'darkwood')
        # Keep the stone foot's inner edge aligned with the timber opening
        # at +/- .82m so it does not intrude into the lower door swing.
        _box('Door frame stone foot',(x,0,.12),(.18,.28,.24),'stone')
    _box('Door lintel',(0,0,2.62),(2,.26,.22),'wood')
    _box('Overdoor plaster transom',(0,.01,2.86),(1.65,.16,.28),'plaster')
    _box('Door frame top beam',(0,0,2.96),(2,.27,.08),'darkwood')
    for x in (-.70,-.35,0,.35,.70):
        _box('Transom upright',(x,-.1,2.86),(.035,.04,.25),'darkwood',.003)

    door_root=asset('A04','Double Wooden Doors','双扇木门','Architecture')
    door_root['movable_parts']='Left door hinge; Right door hinge'
    for side in (-1,1):
        # Closed wooden leaf extents are +/- .815m inside the frame's
        # +/- .82m opening. Offset the pivot behind the rear wood face;
        # a centre-depth hinge made the thick leaf sweep through the jamb.
        hinge=pivot(('Left' if side<0 else 'Right')+' door hinge',(side*.8175,.065,0))
        parts=[]; cx=side*.410
        for dx in (-.3675,.3675):
            parts.append(_box('Door leaf stile',(cx+dx,0,1.225),(.075,.105,2.45),'darkwood'))
        for z in (.07,.82,2.39):
            # Rails join the inside of the stiles, with a 3mm face setback.
            # The former .76m rail lay coplanar over each stile for 4.5cm.
            parts.append(_box('Door leaf cross rail',(cx,0,z),(.664,.099,.11),'wood'))
        parts.append(_box('Recessed lower panel',(cx,.012,.445),(.668,.060,.650),'wood'))
        # Deliberately open upper lattice, with individual bars and no fake
        # opaque black polygon pretending to be a window opening.
        for dx in (-.245,0,.245):
            # Two millimetres of hidden insertion at each horizontal rail
            # removes the former 2cm/1cm lower/upper unsupported gaps.
            parts.append(_box('Door upper lattice vertical',(cx+dx,0,1.605),(.031,.061,1.464),'wood_light',.003))
        for z in (1.09,1.37,1.65,1.93,2.21):
            parts.append(_box('Door upper lattice horizontal',(cx,0,z),(.66,.061,.031),'wood_light',.003))
        for z in (.3,1.23,2.2):
            parts.append(cyl('Door hinge pin',(side*.8175,.065,z),.016,.13,'brass',vertices=10))
        # Mount the compact handle on the solid middle rail, not inside the
        # open lattice. Rail front is y=-.0495 and its z range is .765-.875.
        # The plate back embeds 2mm into timber. A short bronze pin runs
        # continuously from the plate to the hanging ring's upper arc.
        hx=side*.14
        parts.append(cyl('Round bronze handle plate',(hx,-.0525,.82),.034,.010,'brass',vertices=12,rotation=(pi/2,0,0)))
        parts.append(cyl('Door pull supporting pin',(hx,-.068,.823),.009,.024,'brass',vertices=10,rotation=(pi/2,0,0)))
        parts.append(tube('Ring door pull',[(hx+.024*cos(i*2*pi/16),-.082,.800+.024*sin(i*2*pi/16)) for i in range(16)],.0045,'brass',cyclic=True))
        for p in parts: reparent(p,hinge)

    asset('A05','Moon Gate Partition','月洞门隔断','Architecture')
    # Masonry terminates at the timber's inner edges and underside.  The
    # former full-size core duplicated the exposed X=+/-1.4 and Z=3 faces.
    _ring_wall('Moon gate pierced lime plaster',width=2.56,height=2.88)
    for yy in (-.102,.102):
        tube('Circular stone opening surround',[(1.18*cos(i*2*pi/48),yy,1.225+1.18*sin(i*2*pi/48)) for i in range(48)],.045,'stone',cyclic=True)
    for x in (-1.34,1.34): _box('Moon gate edge timber',(x,0,1.44),(.12,.23,2.88),'darkwood')
    _box('Moon gate top beam',(0,0,2.94),(2.8,.24,.12),'wood')

    asset('A06','Wall Corner Module','墙角模块','Architecture')
    _box('Corner wall X',(0,.41,1.63),(1,.18,2.74),'plaster')
    _box('Corner wall Y',(-.41,0,1.63),(.18,.82,2.74),'plaster')
    _box('Corner upright',(-.43,.43,1.63),(.20,.20,2.74),'darkwood')
    # A butt-joined L foundation supports the entire corner upright; the
    # timber and plaster start on its .26m upper plane without penetrating.
    _box('Corner stone X',(-.025,.425,.13),(1.05,.25,.26),'stone')
    _box('Corner stone Y',(-.425,-.10,.13),(.25,.80,.26),'stone')
    _box('Corner crown X',(0,.4,2.91),(1,.23,.15),'wood')
    _box('Corner crown Y',(-.4,-.05,2.91),(.23,.90,.15),'wood')

    asset('A07','Timber Column','立柱','Architecture')
    cyl('Twelve sided timber column',(0,0,1.5),.105,3,'darkwood',vertices=12)
    for z in (.10,2.90):
        cyl('Column turned collar',(0,0,z),.121,.07,'wood',vertices=12)
    _box('Column head block',(0,0,2.98),(.29,.24,.08),'wood')

    asset('A08','Stone Column Base','柱础','Architecture')
    _box('Square pedestal foot',(0,0,.045),(.36,.36,.09),'stone')
    lathe('Faceted drum pedestal',[(0,.085),(.16,.085),(.16,.13),(.125,.18),(.125,.27),(.15,.3),(.15,.34),(0,.34)],'stone',segments=8)

    asset('A09','Cross Beam','横梁','Architecture')
    _box('Main horizontal structural beam',(0,0,.14),(2,.22,.28),'darkwood')
    _box('Fine beam lower reveal',(0,-.117,.052),(1.84,.027,.038),'wood_light',.004)
    for x in (-.86,.86): _box('Beam end joint',(x,0,.155),(.075,.245,.29),'wood')

    asset('A10','Timber Corbel Bracket','简化斗拱承托','Architecture')
    _box('Bracket lower bearing',(0,0,.065),(.20,.24,.13),'darkwood')
    _box('Bracket middle block',(0,0,.17),(.36,.29,.10),'wood')
    _box('Bracket upper block',(0,0,.29),(.56,.31,.12),'darkwood')
    _box('Bracket upper beam seat',(0,0,.405),(.74,.35,.11),'wood')
    for side in (-1,1):
        beam('Diagonal corbel arm',(side*.06,0,.08),(side*.29,0,.34),.095,'wood_light')

    asset('A11','Straight Railing','直栏杆','Architecture')
    _railing_section('Straight',(-.93,0),(.93,0))

    asset('A12','Corner Railing','转角栏杆','Architecture')
    _railing_section('Corner X',(-.47,.47),(.47,.47))
    _railing_section('Corner Y',(-.47,-.47),(-.47,.47),add_end=False)

    asset('A13','Brick Floor Module','砖地板','Architecture')
    # Brick tops remain at .12m; a .11m mortar bed leaves a usable 10mm
    # recessed joint instead of the former 42mm-deep channels.
    _box('Floor mortar substrate',(0,0,.055),(2,2,.110),'stone',.001)
    # Alternating brick courses, with half bricks at the boundaries.
    for row in range(8):
        y=-.875+row*.25
        edges=[-1,-.5,0,.5,1] if row%2==0 else [-1,-.75,-.25,.25,.75,1]
        for j in range(len(edges)-1):
            a,b=edges[j],edges[j+1]
            _box('Fired brick %02d %02d'%(row,j),((a+b)/2,y,.097),((b-a)-.012,.237,.046),'brick',.005)

    asset('A14','Wood Floor Module','木地板','Architecture')
    _box('Wood floor backing',(0,0,.035),(2,2,.07),'darkwood',.002)
    for i in range(8):
        _box('Long floor plank %02d'%i,(-.875+i*.25,0,.094),(.244,2,.052),'wood' if i%3 else 'wood_light',.004)
        for y in (-.87,.87):
            cyl('Wooden floor peg',(-.875+i*.25,y,.121),.009,.003,'darkwood',vertices=6)

    asset('A15','Ceiling Panel','顶棚','Architecture')
    _box('Ceiling upper boards',(0,0,.10),(2,2,.05),'wood')
    for p in (-.95,.95):
        _box('Ceiling edge beam X',(0,p,.04),(2,.10,.08),'darkwood')
        _box('Ceiling edge beam Y',(p,0,.04),(.10,1.8,.08),'darkwood')
    for x in (-.6,-.2,.2,.6):
        _box('Ceiling joist',(x,0,.045),(.075,1.80,.07),'wood_light')

    roof_root=asset('A16','Straight Tiled Roof Slope','直段坡屋顶','Architecture')
    roof_root['origin']='ridge-side module anchor: eave y=-2.6, ridge y=0, ridge z=1.3'
    _roof_panel()
    for col in range(10):
        x=-.9+col*.2
        for row in range(6):
            begin=2.6*row/6+.006
            end=2.6*(row+1)/6-.006
            _barrel_tile('Barrel tile %02d %02d'%(col,row),x,begin,end)
        # Rounded drip ends make the silhouette visibly tile-built.
        cyl('Tile drip medallion',(x,-2.612,.065),.070,.040,'tile',vertices=10,rotation=(pi/2,0,0))
    _box('Timber eave fascia',(0,-2.565,-.025),(2,.11,.13),'darkwood')

    corner_root=asset('A17','Hipped Roof Corner','屋顶转角','Architecture')
    corner_root['origin']='outside hip corner installation anchor; positive X/Y slope inward'
    _hip_panel()
    _box('Hip corner eave fascia X',(1.30,.038,-.025),(2.6,.10,.13),'darkwood')
    _box('Hip corner eave fascia Y',(.038,1.30,-.025),(.10,2.6,.13),'darkwood')

    asset('A18','Roof Ridge Cap','屋脊','Architecture')
    _box('Ridge mounting bed',(0,0,.035),(2,.27,.07),'tile')
    # A rounded ridge made from six distinct capped sections, restrained
    # end profile without exaggerated upturned finials.
    for i in range(6):
        cyl('Ridge rounded section %02d'%i,(-.83333+i/3,0,.125),.12,.326,'tile',vertices=10,rotation=(0,pi/2,0))
    _box('Ridge crown seam',(0,0,.242),(2,.048,.037),'stone',.008)

    asset('A19','Entrance Steps','台阶','Architecture')
    # One closed stepped prism, rather than three nested boxes whose
    # exposed side faces occupied the same X=+/-1 planes. Treads, risers,
    # installation anchor and the three shallow projecting nosings stay put.
    profile=[(-.73,0),(.17,0),(.17,.45),(-.13,.45),
             (-.13,.30),(-.43,.30),(-.43,.15),(-.73,.15)]
    verts=[(x,y,z) for x in (-1,1) for y,z in profile]
    n=len(profile)
    faces=[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]
    faces += [(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)]
    stair=mesh('Continuous solid stair shell',verts,faces,'stone')
    bevel=stair.modifiers.new('Softened stone edges','BEVEL')
    bevel.width=.012; bevel.segments=1
    bpy.context.view_layer.objects.active=stair
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    for y,z in ((-.716,.15),(-.416,.30),(-.116,.45)):
        _box('Step nosing',(0,y,z-.012),(2.02,.036,.048),'stone',.006)

    asset('A20','Door Threshold','门槛','Architecture')
    _box('Stone threshold base',(0,0,.055),(1.72,.30,.11),'stone')
    _box('Raised hardwood threshold',(0,0,.135),(1.64,.18,.10),'darkwood',.014)
    for x in (-.77,.77):
        _box('Threshold bronze end strap',(x,0,.19),(.055,.18,.008),'brass',.002)

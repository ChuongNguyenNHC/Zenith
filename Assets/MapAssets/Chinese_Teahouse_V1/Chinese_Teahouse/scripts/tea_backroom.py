"""Original low-poly tea service and backroom assets for Chinese Teahouse.

No external geometry or textures.  All dimensions are metres.  Local Z=0 is the
support plane; movable parts are parented to explicitly named pivot empties.
"""
from shared import *
from math import sin, cos, pi, sqrt
from mathutils import Vector
import random


def _ring(name, radius, z, thickness, height, mat, segments=20):
    return lathe(name, [(radius-thickness, z), (radius, z),
                       (radius, z+height), (radius-thickness, z+height),
                       (radius-thickness, z)], mat, segments=segments)


def _loop(name, points, thickness, mat, cyclic=False):
    return tube(name, points, thickness, mat, cyclic=cyclic)


def _spout(name, points, radii, wall, mat, sides=12):
    """Watertight bent ceramic tube, including its annular open end lips."""
    pts = [Vector(p) for p in points]
    verts = []
    for inner in (False, True):
        for i, p in enumerate(pts):
            direction = (pts[min(i+1, len(pts)-1)]-pts[max(i-1, 0)]).normalized()
            across = Vector((0, 1, 0))
            up = direction.cross(across).normalized()
            radius = radii[i] - (wall if inner else 0)
            for j in range(sides):
                a = j*2*pi/sides
                verts.append(tuple(p+radius*(across*cos(a)+up*sin(a))))
    faces = []
    n = len(pts)*sides
    for layer in (0, 1):
        off = layer*n
        for i in range(len(pts)-1):
            for j in range(sides):
                a = off+i*sides+j
                b = off+i*sides+(j+1)%sides
                f = (a, b, b+sides, a+sides)
                faces.append(f if layer == 0 else tuple(reversed(f)))
    for i in (0, len(pts)-1):
        for j in range(sides):
            a = i*sides+j
            b = i*sides+(j+1)%sides
            faces.append((a, n+a, n+b, b))
    return mesh(name, verts, faces, mat)


def _leaf(name, center, length, width, mat, rotation=0):
    x, y, z = center
    coords = [(-length/2, 0, 0), (0, -width/2, 0),
              (length/2, 0, 0), (0, width/2, 0),
              (0, 0, width*.13), (0, 0, -width*.035)]
    verts = [(x+u*cos(rotation)-v*sin(rotation),
              y+u*sin(rotation)+v*cos(rotation), z+w) for u, v, w in coords]
    faces = [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4),
             (1, 0, 5), (2, 1, 5), (3, 2, 5), (0, 3, 5)]
    return mesh(name, verts, faces, mat)


def _cake(name, loc=(0, 0, 0), radius=.044, height=.026):
    x, y, z = loc
    lathe(name+' baked pastry', [(0, 0), (radius*.78, 0),
          (radius, height*.2), (radius, height*.65),
          (radius*.92, height*.91), (radius*.72, height), (0, height)],
          'wood_light', loc=loc, segments=16)
    for i in range(8):
        a = 2*pi*i/8
        _leaf(name+' stamped petal',
              (x+radius*.30*cos(a), y+radius*.30*sin(a), z+height+.0006),
              radius*.47, radius*.17, 'bamboo', a)
    cyl(name+' central stamp', (x, y, z+height+.0009), radius*.095, .0016,
        'wood', vertices=8)


def _stave(name, r0, r1, z0, z1, angle, span, thickness, mat):
    verts=[]
    for z, r in ((z0, r0), (z1, r1)):
        for radius in (r, r-thickness):
            for a in (angle-span/2, angle+span/2):
                verts.append((radius*cos(a), radius*sin(a), z))
    return mesh(name, verts, [(0,1,5,4),(2,6,7,3),(0,4,6,2),
                             (1,3,7,5),(0,2,3,1),(4,5,7,6)], mat)


def _stove_body():
    """A hollow masonry cylinder with a real front firebox aperture."""
    sides=24
    levels=(.037, .065, .136, .206)
    verts=[]
    for r in (.134, .109):
        for z in levels:
            for j in range(sides):
                a=2*pi*j/sides
                verts.append((r*cos(a),r*sin(a),z))
    off=len(levels)*sides
    faces=[]
    # Front is negative Y.  Four panels are left out across the firebox.
    for k in range(len(levels)-1):
        for j in range(sides):
            if k == 1 and j in (16,17,18,19):
                continue
            nj=(j+1)%sides
            a=k*sides+j; b=k*sides+nj
            faces.extend([(a,b,b+sides,a+sides),
                          (off+a+sides,off+b+sides,off+b,off+a)])
            for edge in ((a,b),(b,b+sides),(b+sides,a+sides),(a+sides,a)):
                # Add aperture reveal faces only on opening boundaries.
                u,v=edge
                zu,zv=u//sides,v//sides
                ju,jv=u%sides,v%sides
                at_lower=(zu == zv == 1 and j in (16,17,18,19) and k == 0)
                at_upper=(zu == zv == 2 and j in (16,17,18,19) and k == 2)
                at_side=(ju == jv and ju in (16,20) and k == 1)
                if at_lower or at_upper or at_side:
                    faces.append((u,off+u,off+v,v))
    for k in (0,len(levels)-1):
        for j in range(sides):
            a=k*sides+j; b=k*sides+(j+1)%sides
            faces.append((a,off+a,off+b,b))
    return mesh('Open firebox masonry shell',verts,faces,'brick')


def build():
    root=asset('C01','Teapot','茶壶','Teaware')
    lathe('Rounded teapot body',[(0,0),(.052,0),(.064,.011),(.085,.040),
          (.092,.091),(.077,.142),(.047,.162),(.047,.171),(.039,.171),
          (.039,.156),(.066,.136),(.080,.088),(.071,.039),(.050,.013),(0,.013)],
          'celadon',segments=24)
    _ring('Teapot foot',.060,0,.007,.008,'celadon')
    _spout('Open tapered pouring spout',[(.070,0,.070),(.104,0,.091),
           (.131,0,.133),(.164,0,.158)],[.026,.024,.021,.017],.005,'celadon')
    _loop('Teapot curved handle',[(-.068,0,.138),(-.105,0,.160),
          (-.143,0,.146),(-.155,0,.108),(-.142,0,.068),(-.090,0,.047)],.011,'celadon')
    p=pivot('Teapot lid lift pivot',(0,0,.166))
    lid=lathe('Teapot separate lid',[(0,.169),(.051,.169),(.053,.175),
              (.043,.183),(.018,.187),(0,.187)],'celadon',segments=24)
    knob=lathe('Teapot lid knob',[(0,.185),(.011,.185),(.014,.197),
               (.010,.206),(0,.207)],'celadon',segments=16)
    reparent(lid,p); reparent(knob,p)
    root['movable_parts']='Teapot lid lift pivot: vertical lift, lid and knob'

    root=asset('C02','Gaiwan','盖碗','Teaware')
    lathe('Gaiwan saucer',[(0,0),(.043,0),(.057,.007),(.065,.015),
          (.064,.020),(.054,.014),(.035,.008),(0,.008)],'porcelain',segments=24)
    lathe('Gaiwan open bowl',[(0,.008),(.027,.008),(.029,.016),(.045,.034),
          (.060,.070),(.060,.075),(.056,.075),(.041,.036),(.023,.018),(0,.018)],
          'celadon',segments=24)
    p=pivot('Gaiwan lid lift pivot',(0,0,.071))
    reparent(lathe('Gaiwan separate domed lid',[(0,.071),(.057,.071),
          (.059,.075),(.037,.087),(.014,.091),(0,.091)],'celadon',segments=24),p)
    reparent(lathe('Gaiwan lid handle',[(0,.089),(.012,.089),(.013,.104),
          (.019,.109),(.019,.113),(0,.113)],'celadon',segments=16),p)
    root['movable_parts']='Gaiwan lid lift pivot: vertical lift'

    asset('C03','Fairness_Pitcher','公道杯','Teaware')
    lathe('Open serving pitcher',[(0,0),(.033,0),(.051,.024),(.056,.065),
          (.048,.104),(.052,.115),(.046,.115),(.042,.103),(.049,.064),
          (.044,.028),(.028,.009),(0,.009)],'porcelain',segments=24)
    _spout('Pitcher pouring lip',[(.042,0,.099),(.063,0,.110),(.080,0,.116)],
           [.018,.017,.013],.004,'porcelain',sides=12)
    _loop('Pitcher loop handle',[(-.041,0,.098),(-.070,0,.105),
          (-.083,0,.078),(-.075,0,.045),(-.050,0,.034)],.007,'celadon')
    _ring('Pitcher foot ring',.034,0,.005,.005,'celadon')

    asset('C04','Tea_Strainer','茶滤','Teaware')
    lathe('Strainer shallow bowl rim',[(.021,.006),(.039,.024),(.041,.029),
          (.037,.031),(.034,.024),(.019,.009),(.021,.006)],'brass',segments=20)
    for i in range(-3,4):
        d=i*.005; h=sqrt(max(.020**2-d*d,.000001))
        beam('Strainer mesh wire X',(-h,d,.008),(h,d,.008),.0011,'brass')
        beam('Strainer mesh wire Y',(d,-h,.008),(d,h,.008),.0011,'brass')
    beam('Strainer neck',(.034,0,.025),(.062,0,.025),.006,'brass')
    cube('Strainer bamboo handle',(.087,0,.025),(.059,.015,.010),'bamboo',bevel=.005)

    asset('C05','Strainer_Stand','茶滤架','Teaware')
    lathe('Strainer stand drip saucer',[(0,0),(.044,0),(.048,.006),
          (.047,.015),(.041,.015),(.037,.007),(0,.007)],'celadon',segments=20)
    for x in (-.038,.038):
        beam('Strainer stand leg',(x,0,.010),(x,0,.086),.008,'bamboo')
    _ring('Strainer support ring',.042,.082,.006,.009,'bamboo',segments=20)

    asset('C06','Small_Teacup','小茶杯','Teaware')
    lathe('Open thick wall teacup',[(0,0),(.021,0),(.023,.005),(.028,.013),
          (.038,.045),(.041,.058),(.041,.062),(.037,.062),(.034,.046),
          (.024,.014),(.020,.009),(0,.009)],'celadon',segments=20)
    _ring('Teacup foot',.023,0,.004,.005,'celadon')

    asset('C07','Tall_Cup','高杯','Teaware')
    lathe('Tall aroma cup',[(0,0),(.026,0),(.029,.006),(.033,.025),
          (.036,.095),(.038,.108),(.034,.108),(.032,.093),(.028,.025),
          (.022,.010),(0,.010)],'porcelain',segments=20)
    _ring('Tall cup blue foot',.029,.004,.004,.008,'celadon')

    asset('C08','Cup_Saucer','杯托','Teaware')
    lathe('Celadon cup saucer',[(0,0),(.039,0),(.054,.004),(.061,.012),
          (.060,.018),(.053,.014),(.037,.007),(0,.007)],'celadon',segments=24)
    _ring('Saucer cup locating ridge',.029,.007,.002,.002,'celadon')

    asset('C09','Tea_Tray','茶盘','Teaware')
    cube('Tea tray sealed catch pan',(0,0,.009),(.405,.268,.018),'darkwood',bevel=.009)
    for x in (-.196,.196):
        cube('Tea tray side rail',(x,0,.029),(.017,.270,.030),'wood',bevel=.005)
    for y in (-.128,.128):
        cube('Tea tray end rail',(0,y,.029),(.380,.014,.030),'wood',bevel=.005)
    for i in range(12):
        x=(i-5.5)*.030
        cube('Tea tray removable drain slat',(x,0,.028),(.023,.231,.010),'bamboo',bevel=.002)

    root=asset('C10','Tea_Caddy','茶叶罐','Teaware')
    lathe('Open tea caddy',[(0,0),(.050,0),(.058,.009),(.060,.110),
          (.053,.129),(.051,.141),(.044,.141),(.045,.130),(.052,.109),
          (.050,.015),(0,.012)],'celadon',segments=20)
    _ring('Tea caddy base band',.059,.010,.004,.009,'brass')
    # A leaf motif is intentionally non-textual; no fabricated characters.
    emblem=_leaf('Caddy leaf emblem',(0,0,0),.037,.015,'brass',pi/4)
    for vertex in emblem.data.vertices:
        vx,vy,vz=vertex.co
        vertex.co=(vx,-sqrt(.060**2-vx**2)-.0003-vz,.077+vy)
    p=pivot('Tea caddy lid lift pivot',(0,0,.138))
    reparent(lathe('Tea caddy separate lid',[(0,.140),(.058,.140),(.059,.150),
          (.053,.161),(.030,.164),(0,.164)],'celadon',segments=20),p)
    reparent(cyl('Caddy lid knob',(0,0,.169),.012,.014,'brass',vertices=16),p)
    root['movable_parts']='Tea caddy lid lift pivot: vertical lift'

    asset('C11','Tea_Scoop','茶则','Teaware')
    verts=[]; sections=10
    for x in (-.083,.075):
        for radius in (.027,.022):
            for j in range(sections+1):
                a=(-70+140*j/sections)*pi/180
                verts.append((x,radius*sin(a),.027-radius*cos(a)))
    stride=sections+1; endoff=2*stride; faces=[]
    for j in range(sections):
        faces.extend([(j,j+1,endoff+j+1,endoff+j),
                      (stride+j,endoff+stride+j,endoff+stride+j+1,stride+j+1),
                      (j,stride+j,stride+j+1,j+1),
                      (endoff+j,endoff+j+1,endoff+stride+j+1,endoff+stride+j)])
    for j in (0,sections):
        faces.append((j,endoff+j,endoff+stride+j,stride+j))
    mesh('Hollow bamboo tea scoop',verts,faces,'bamboo')
    for x in (-.068,.060):
        _loop('Scoop bamboo growth ring',[(x,.027*sin(a),.027-.027*cos(a)+.001)
              for a in [-70*pi/180+i*140*pi/180/10 for i in range(11)]],.0014,'wood')

    asset('C12','Tea_Tongs','茶夹','Teaware')
    for sign in (-1,1):
        beam('Tea tong bamboo spring',(-.077,sign*.003,.006),(.023,sign*.012,.006),.006,'bamboo')
        beam('Tea tong tapered jaw',(.023,sign*.012,.006),(.079,sign*.020,.006),.005,'bamboo')
        cube('Tea tong grip tip',(.077,sign*.020,.006),(.014,.009,.010),'wood',bevel=.002)
    cube('Tea tongs joined heel',(-.077,0,.006),(.015,.013,.012),'wood',bevel=.004)

    asset('C13','Tea_Brush','茶刷','Teaware')
    cyl('Tea brush turned handle',(-.025,0,.013),.011,.127,'wood',vertices=12,rotation=(0,pi/2,0))
    cyl('Tea brush binding ferrule',(.043,0,.013),.014,.015,'brass',vertices=12,rotation=(0,pi/2,0))
    for j in range(-3,4):
        for k in range(2):
            beam('Tea brush bristle tuft',(.048,j*.0035,.009+k*.006),
                 (.082+(.003 if j%2 else 0),j*.005,.009+k*.006),.0035,'bamboo')

    asset('C14','Tea_Towel','茶巾','Teaware')
    # Two visibly folded, slightly undulating closed cloth surfaces.
    for layer in range(2):
        verts=[]; nx=8; ny=5
        for bottom in (True,False):
            for i in range(nx+1):
                x=-.125+.250*i/nx
                for j in range(ny+1):
                    y=-.081+.162*j/ny+(layer*.005)
                    z=.003+layer*.005+(.002 if not bottom else 0)+.0014*sin(i*pi/2+j*.6)
                    verts.append((x,y,z))
        count=(nx+1)*(ny+1); faces=[]
        for i in range(nx):
            for j in range(ny):
                a=i*(ny+1)+j; b=a+ny+1
                faces.extend([(a,b,b+1,a+1),(count+a+1,count+b+1,count+b,count+a)])
        edge=[j for j in range(ny+1)]+[i*(ny+1)+ny for i in range(1,nx+1)]
        edge += [nx*(ny+1)+j for j in range(ny-1,-1,-1)]
        edge += [i*(ny+1) for i in range(nx-1,0,-1)]
        for i,a in enumerate(edge):
            b=edge[(i+1)%len(edge)]; faces.append((a,count+a,count+b,b))
        mesh('Folded woven tea towel',verts,faces,'cloth')
    for y in (-.071,.075):
        _loop('Towel stitched border',[(-.120,y,.011),(-.060,y,.010),
              (0,y,.011),(.060,y,.010),(.120,y,.011)],.001,'bamboo')

    asset('C15','Pressed_Tea_Cake','茶饼','Teaware')
    lathe('Pressed tea cake',[(0,0),(.073,0),(.083,.006),(.084,.019),
          (.078,.027),(.065,.029),(.012,.027),(0,.020)],'tea',segments=24)
    rng=random.Random(1903)
    for i in range(22):
        a=rng.random()*2*pi; r=.020+rng.random()*.051
        _leaf('Compressed tea leaf',(r*cos(a),r*sin(a),.028),
              .014+rng.random()*.010,.003+rng.random()*.003,
              'wood' if i%4 == 0 else 'tea',rng.random()*pi)

    asset('C16','Bamboo_Utensil_Holder','竹制收纳筒','Teaware')
    lathe('Hollow bamboo holder',[(0,0),(.037,0),(.043,.006),(.043,.127),
          (.039,.133),(.035,.131),(.035,.013),(0,.013)],'bamboo',segments=20)
    for z in (.014,.104):
        _ring('Bamboo node ring',.045,z,.004,.008,'wood',segments=20)
    for i in range(12):
        a=2*pi*i/12
        beam('Holder bamboo grain',(.043*cos(a),.043*sin(a),.031),
             (.043*cos(a),.043*sin(a),.094),.0014,'wood_light')

    root=asset('D01','Boiling_Kettle','烧水壶','Backroom')
    lathe('Iron boiling kettle',[(0,0),(.080,0),(.120,.025),(.139,.090),
          (.126,.178),(.078,.219),(.070,.225),(.062,.225),(.061,.210),
          (.112,.173),(.123,.090),(.105,.037),(.076,.016),(0,.016)],
          'charcoal',segments=24)
    _spout('Kettle open spout',[(.099,0,.074),(.150,0,.103),(.180,0,.170),
           (.207,0,.195)],[.033,.031,.024,.020],.006,'charcoal')
    _loop('Kettle overhead bail',[(-.107,0,.153),(-.148,0,.237),
          (-.124,0,.324),(-.071,0,.360),(0,0,.369),(.071,0,.360),
          (.123,0,.324),(.146,0,.237),(.106,0,.153)],.011,'brass')
    for x in (-.110,.110):
        cyl('Bail attachment boss',(x,0,.160),.020,.021,'brass',vertices=12,rotation=(0,pi/2,0))
    p=pivot('Kettle lid lift pivot',(0,0,.223))
    reparent(lathe('Kettle separate lid',[(0,.224),(.080,.224),(.081,.233),
          (.061,.247),(.020,.251),(0,.251)],'charcoal',segments=24),p)
    reparent(cyl('Kettle wooden lid knob',(0,0,.263),.019,.027,'wood',vertices=12),p)
    root['movable_parts']='Kettle lid lift pivot: vertical lift'

    asset('D02','Tea_Brazier','煮茶炉','Backroom')
    for i in range(3):
        a=2*pi*i/3
        cyl('Brazier raised foot',(.090*cos(a),.090*sin(a),.025),.021,.050,'charcoal',vertices=8)
    _stove_body()
    cyl('Brazier firebox floor',(0,0,.043),.115,.016,'charcoal',vertices=24)
    _ring('Brazier iron bottom hoop',.138,.046,.010,.014,'charcoal',segments=24)
    _ring('Brazier thick top rim',.144,.200,.027,.018,'charcoal',segments=24)
    for x in (-.070,0,.070):
        beam('Brazier pot supporting grate',(x,-.098,.223),(x,.098,.223),.015,'charcoal')
    for i in range(7):
        a=i*2*pi/7
        cyl('Brazier visible charcoal',(.067*cos(a),.067*sin(a),.065),.023,.027,
            'charcoal',vertices=6,rotation=(.1*cos(a),.1*sin(a),a))
    cyl('Brazier ember bed',(0,0,.052),.084,.006,'red',vertices=16)

    asset('D03','Charcoal_Basket','炭筐','Backroom')
    cyl('Charcoal basket woven base',(0,0,.010),.123,.020,'wood',vertices=20)
    for i in range(18):
        a=2*pi*i/18
        _stave('Basket upright wicker',.120,.156,.017,.221,a,.085,.010,'bamboo')
    for z in (.030,.065,.105,.145,.185,.220):
        r=.120+.036*(z/.221)
        _ring('Basket horizontal woven band',r+.007,z,.012,.016,'bamboo',segments=16)
    for sign in (-1,1):
        _loop('Basket carrying ear',[(sign*.137,-.045,.181),(sign*.182,-.044,.253),
              (sign*.195,0,.273),(sign*.182,.044,.253),(sign*.137,.045,.181)],.009,'wood')
    rng=random.Random(313)
    for i in range(14):
        a=i*2.4; r=.025+.082*(i%5)/4
        cyl('Basket rough charcoal piece',(r*cos(a),r*sin(a),.154+(i%3)*.022),
            .029+rng.random()*.014,.070+rng.random()*.032,'charcoal',vertices=5,
            rotation=(rng.uniform(-.6,.6),rng.uniform(-.6,.6),a))

    asset('D04','Water_Jar','水缸','Backroom')
    lathe('Large open glazed water jar',[(0,0),(.166,0),(.202,.037),(.244,.136),
          (.265,.300),(.243,.453),(.192,.545),(.191,.579),(.205,.589),
          (.205,.607),(.177,.607),(.174,.572),(.174,.550),(.220,.449),
          (.239,.300),(.222,.149),(.180,.052),(0,.033)],'celadon',segments=24)
    cyl('Water surface',(0,0,.479),.203,.006,'water',vertices=24)
    _ring('Jar unglazed foot',.184,.008,.014,.022,'wood',segments=24)

    asset('D05','Wooden_Bucket','木桶','Backroom')
    cyl('Bucket bottom',(0,0,.012),.123,.024,'wood',vertices=16)
    for i in range(16):
        _stave('Bucket individual wood stave',.124,.165,.010,.281,
               2*pi*i/16,2*pi/16-.012,.014,'wood' if i%3 else 'wood_light')
    for z in (.052,.229):
        r=.124+.041*(z-.010)/.271
        _ring('Bucket iron binding band',r+.004,z,.010,.022,'charcoal',segments=16)
    _loop('Bucket arched bail',[(-.164,0,.250),(-.189,0,.341),
          (-.142,0,.440),(-.074,0,.480),(0,0,.492),(.074,0,.480),
          (.142,0,.440),(.189,0,.341),(.164,0,.250)],.010,'charcoal')
    cyl('Bucket turned carrying grip',(0,0,.493),.018,.139,'wood_light',vertices=12,rotation=(0,pi/2,0))

    asset('D06','Wash_Basin','洗盆','Backroom')
    lathe('Open washing basin',[(0,0),(.139,0),(.158,.012),(.212,.077),
          (.227,.105),(.230,.113),(.219,.120),(.211,.111),(.194,.079),
          (.148,.026),(0,.026)],'porcelain',segments=24)
    _ring('Wash basin glazed blue lip',.230,.105,.012,.008,'celadon',segments=24)

    asset('D07','Preparation_Table','备餐工作台','Backroom')
    for x in (-.530,.530):
        for y in (-.250,.250):
            cube('Prep table tapered-look leg',(x,y,.410),(.065,.065,.820),'darkwood',bevel=.006)
            cube('Prep table foot ferrule',(x,y,.032),(.071,.071,.064),'charcoal',bevel=.005)
    for y in (-.254,.254):
        cube('Prep table long apron',(0,y,.763),(1.110,.039,.114),'wood',bevel=.003)
        cube('Prep table lower rail',(0,y,.186),(1.115,.041,.066),'darkwood',bevel=.003)
    for x in (-.530,.530):
        cube('Prep table end apron',(x,0,.763),(.039,.503,.114),'wood',bevel=.003)
    for i in range(5):
        cube('Prep table lower shelf plank',(0,(i-2)*.100,.226),(1.104,.094,.023),'wood',bevel=.003)
    cube('Prep table thick worktop',(0,0,.848),(1.220,.675,.059),'wood_light',bevel=.012)
    cube('Prep table splash board',(0,.307,.925),(1.215,.033,.152),'wood',bevel=.009)

    asset('D08','Cutting_Board','砧板','Backroom')
    cube('Cutting board rounded slab',(-.025,0,.012),(.326,.238,.024),'wood_light',bevel=.017)
    cube('Cutting board handle neck',(.158,0,.012),(.080,.063,.024),'wood_light',bevel=.013)
    _loop('Cutting board hanging handle',[(.211+.030*cos(i*2*pi/16),
          .030*sin(i*2*pi/16),.012) for i in range(16)],.011,'wood_light',cyclic=True)
    for y in (-.066,-.017,.045):
        beam('Board shallow knife mark',(-.094,y,.0248),(.058,y+.015,.0248),.0007,'wood')

    asset('D09','Kitchen_Cleaver','厨房刀','Backroom')
    # A full tang cleaver, resting on its side, with a visibly bevelled edge.
    mesh('Cleaver forged steel blade',[(-.047,-.044,.004),(.135,-.044,.004),
         (.147,.041,.004),(-.047,.045,.004),(-.047,-.037,.009),
         (.132,-.037,.009),(.142,.040,.009),(-.047,.044,.009)],
         [(0,1,2,3),(4,7,6,5),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],'steel')
    cube('Cleaver full tang',(-.097,.026,.006),(.134,.022,.007),'steel',bevel=.003)
    cube('Cleaver walnut grip',(-.121,.026,.008),(.112,.034,.014),'darkwood',bevel=.008)
    for x in (-.155,-.120,-.086):
        cyl('Cleaver brass handle rivet',(x,.026,.016),.003,.002,'brass',vertices=8)

    root=asset('D10','Bamboo_Steamer','竹蒸笼','Backroom')
    cyl('Steamer bottom grid base',(0,0,.014),.139,.022,'bamboo',vertices=24)
    for i in range(24):
        _stave('Steamer vertical bamboo strip',.151,.151,.012,.128,
               i*2*pi/24,2*pi/24-.014,.009,'bamboo' if i%3 else 'wood_light')
    for z in (.011,.102):
        _ring('Steamer outer binding band',.156,z,.008,.020,'wood',segments=24)
    p=pivot('Steamer lid lift pivot',(0,0,.127))
    reparent(lathe('Steamer separate domed lid',[(0,.129),(.158,.129),
          (.160,.143),(.142,.158),(.077,.177),(0,.182)],'bamboo',segments=24),p)
    reparent(_ring('Steamer lid rim',.162,.129,.009,.018,'wood',segments=24),p)
    for i in range(-5,6):
        x=i*.024; reach=sqrt(max(.143**2-x*x,0))
        points=[]
        for j in range(9):
            y=-reach+2*reach*j/8
            r=sqrt(x*x+y*y)
            if r <= .077:
                z=.182-.005*r/.077
            elif r <= .142:
                z=.177-.019*(r-.077)/.065
            else:
                z=.158-.015*(r-.142)/.018
            points.append((x,y,z+.002))
        reparent(_loop('Steamer lid woven rib',points,.003,'wood_light'),p)
    reparent(_loop('Steamer bamboo lid loop',[(-.028,0,.181),(-.027,0,.207),
          (0,0,.219),(.027,0,.207),(.028,0,.181)],.006,'wood'),p)
    root['movable_parts']='Steamer lid lift pivot: vertical lift with lid weave and handle'

    asset('D11','Dim_Sum_Plate','茶点盘','Backroom')
    lathe('Tea snack serving platter',[(0,0),(.095,0),(.119,.008),(.139,.026),
          (.138,.034),(.127,.031),(.103,.014),(0,.013)],'porcelain',segments=24)
    _ring('Serving platter celadon edge',.139,.025,.006,.007,'celadon',segments=24)
    for i in range(3):
        a=2*pi*i/3+pi/6
        _cake('Plated lotus pastry',(.055*cos(a),.055*sin(a),.015),.033,.024)

    asset('D12','Lotus_Pastry','独立糕点','Backroom')
    _cake('Lotus blossom tea pastry')

    # Every export has its true support plane at local Z=0, including shallow
    # tools whose construction uses a round cross section or folded surfaces.
    bpy.context.view_layer.update()
    for code in ([f'C{i:02d}' for i in range(1,17)] +
                 [f'D{i:02d}' for i in range(1,13)]):
        entry=ASSETS[code]
        bottom=min((o.matrix_world @ Vector(corner)).z
                   for o in entry['objects'] if o.type == 'MESH'
                   for corner in o.bound_box)
        for o in entry['objects']:
            if o.parent == entry['root']:
                o.location.z -= bottom
    bpy.context.view_layer.update()

"""Original Jiangnan teahouse furniture and decoration, metres, fronts -Y.

29 assets: B01-B12 and E01-E17. All geometry is authored procedurally.
Copyright is governed by the pack's license, not the reference product.
"""
from shared import *
import math
from math import sin, cos, pi


def _rod(name, a, b, radius, mat, vertices=6):
    va,vb=Vector(a),Vector(b)
    ob=cyl(name,(va+vb)*.5,radius,(vb-va).length,mat,vertices)
    ob.rotation_euler=(vb-va).to_track_quat('Z','Y').to_euler()
    return ob


def _leg(name, x, y, height=.70, radius=.037):
    # Slightly tapered turned legs, with a practical square foot collar.
    lathe(name, [(0, 0), (radius*.72, 0), (radius*.72, .055),
                 (radius*.91, .075), (radius*.77, .11),
                 (radius*.93, height-.075), (radius, height-.045),
                 (radius, height), (0, height)], 'wood', (x, y, 0), 8)


def _splayed_square_leg(name, foot_xy, top_xy, height, foot_width, top_width, mat='wood'):
    """Continuous timber with horizontal sole and tenon embedded in the seat."""
    verts=[]
    for (x,y),z,w in ((foot_xy,0,foot_width),(top_xy,height,top_width)):
        verts.extend((x+sx*w/2,y+sy*w/2,z) for sx,sy in ((-1,-1),(1,-1),(1,1),(-1,1)))
    ob=mesh(name,verts,[(0,3,2,1),(4,5,6,7),(0,1,5,4),
                        (1,2,6,5),(2,3,7,6),(3,0,4,7)],mat)
    bevel=ob.modifiers.new('Small timber edge bevel','BEVEL');bevel.width=.002;bevel.segments=1
    bpy.context.view_layer.objects.active=ob
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    return ob


def _table_frame(width, depth, top=.76):
    leg_h = top-.055
    for x in (-width/2+.10, width/2-.10):
        for y in (-depth/2+.10, depth/2-.10):
            _leg('Turned_leg', x, y, leg_h)
    for y in (-depth/2+.09, depth/2-.09):
        cube('Mortised_apron', (0, y, top-.14), (width-.14, .047, .17), 'darkwood', .012)
        cube('Apron_inlay', (0, y-.027 if y<0 else y+.027, top-.09),
             (width-.23, .009, .012), 'wood_light', .003)
    for x in (-width/2+.09, width/2-.09):
        cube('End_apron', (x, 0, top-.14), (.047, depth-.14, .17), 'darkwood', .008)


def _framed_panel(name, x, y, z, width, height, face='wood', frame='darkwood'):
    cube(name+'_panel', (x,y,z), (width-.065,.025,height-.06), face, .008)
    for sx in (-1,1):
        cube(name+'_stile', (x+sx*(width-.04)/2,y-.006,z), (.04,.045,height), frame, .007)
    for sz in (-1,1):
        cube(name+'_rail', (x,y-.007,z+sz*(height-.04)/2), (width,.045,.04), frame, .006)


def _leaf(name, center, direction, length=.22, width=.045, mat='leaf'):
    x,y,z=center
    dx,dy,dz=direction
    mag=(dx*dx+dy*dy+dz*dz)**.5
    dx,dy,dz=dx/mag,dy/mag,dz/mag
    side=(-dy,dx,0)
    sm=max((side[0]**2+side[1]**2)**.5,.001)
    sx,sy=side[0]/sm*width,side[1]/sm*width
    verts=[(x,y,z),(x+dx*length*.45+sx,y+dy*length*.45+sy,z+dz*length*.45),
           (x+dx*length,y+dy*length,z+dz*length),
           (x+dx*length*.45-sx,y+dy*length*.45-sy,z+dz*length*.45),
           (x+dx*length*.43,y+dy*length*.43,z+dz*length*.43+.018)]
    mesh(name,verts,[(0,1,4),(1,2,4),(2,3,4),(3,0,4),(3,2,1,0)],mat)


def _bamboo_stem(name,x,y,height,r=.025,lean=(0,0), leaves=True):
    steps=max(3,int(height/.30))
    for i in range(steps):
        za=.03+height*i/steps
        zb=.03+height*(i+1)/steps
        a=(x+lean[0]*i/steps,y+lean[1]*i/steps,za)
        b=(x+lean[0]*(i+1)/steps,y+lean[1]*(i+1)/steps,zb)
        _rod(name+'_internode',a,b,r*.85,'bamboo')
        cyl(name+'_node',b,r*1.05,.020,'wood_light',6)
        if leaves and i>=1:
            ang=i*2.30+x*7
            end=(b[0]+cos(ang)*.28,b[1]+sin(ang)*.28,b[2]+.10)
            _rod(name+'_branch',b,end,.0045,'bamboo')
            for j in range(3):
                t=.28+j*.27
                p=(b[0]+(end[0]-b[0])*t,b[1]+(end[1]-b[1])*t,b[2]+.07*t)
                a2=ang+(-.52 if j%2 else .52)
                _leaf(name+'_leaf',p,(cos(a2),sin(a2),-.23),.20,.034)


def _lantern(name, long=False):
    radius=.155 if long else .235
    bottom=.17
    body_h=.57 if long else .43
    profile=[(0,bottom),(radius*.48,bottom),(radius*.82,bottom+body_h*.10),
             (radius,bottom+body_h*.30),(radius*1.01,bottom+body_h*.55),
             (radius*.88,bottom+body_h*.85),(radius*.5,bottom+body_h),(0,bottom+body_h)]
    lathe(name+'_silk',profile,'red',segments=16)
    for i in range(8):
        a=2*pi*i/8
        pts=[(r*cos(a),r*sin(a),z) for r,z in profile[1:-1]]
        tube(name+'_rib',pts,.0035,'brass')
    for z in (bottom-.007,bottom+body_h+.008):
        cyl(name+'_collar',(0,0,z),radius*.53,.032,'darkwood',16)
        cyl(name+'_rim',(0,0,z+.018),radius*.57,.009,'brass',16)
    beam(name+'_hanger',(0,0,bottom+body_h+.024),(0,0,bottom+body_h+.15),.014,'darkwood')
    for i in range(7):
        a=2*pi*i/7
        beam(name+'_tassel',(.028*cos(a),.028*sin(a),.025),
             (.025*cos(a),.025*sin(a),bottom-.018),.009,'red')
    cyl(name+'_tassel_knot',(0,0,.13),.036,.045,'brass',10)


def build():
    roots=[]

    roots.append(asset('B01','Square Tea Table','方茶桌','Furniture'))
    _table_frame(1.05,1.05)
    cube('Table_top',(0,0,.7325),(1.05,1.05,.055),'wood',.018)
    cube('Inset_top',(0,0,.762),( .87,.87,.010),'wood_light',.011)
    for x in (-.47,.47):
        cube('Top_edge',(x,0,.768),(.018,.94,.009),'darkwood',.003)

    roots.append(asset('B02','Round Tea Table','圆茶桌','Furniture'))
    cyl('Round_top',(0,0,.73),.575,.06,'wood',32)
    cyl('Inset_round_top',(0,0,.764),.51,.010,'wood_light',32)
    lathe('Circular_apron',[(.49,.60),(.52,.60),(.52,.71),(.49,.71),(.49,.60)],'darkwood',segments=24)
    for a in (pi/4,pi*3/4,pi*5/4,pi*7/4):
        _leg('Round_table_leg',.365*cos(a),.365*sin(a),.70,.040)
    for y in (-.258,.258):
        beam('Low_stretcher',(-.258,y,.22),(.258,y,.22),.035,'wood')

    roots.append(asset('B03','Long Tea Table','长茶桌','Furniture'))
    _table_frame(1.80,.75)
    cube('Long_table_top',(0,0,.7325),(1.80,.75,.055),'wood',.016)
    for i in range(4):
        cube('Top_plank',(-.60+i*.4,0,.762),(.394,.65,.010),'wood_light',.003)

    roots.append(asset('B04','Long Bench','长凳','Furniture'))
    cube('Bench_seat',(0,0,.4075),(1.20,.34,.045),'wood',.014)
    for x in (-.45,.45):
        for y in (-.108,.108):
            _splayed_square_leg('Splayed_leg',(x*1.05,y*1.22),(x,y),.393,.048,.053)
        cube('Leg_tie',(x,0,.15),(.041,.29,.04),'darkwood',.005)
    beam('Bench_stretcher',(-.455,0,.15),(.455,0,.15),.036,'darkwood')
    for y in (-.125,.125):
        cube('Seat_apron',(0,y,.355),(1.02,.033,.07),'darkwood',.008)

    roots.append(asset('B05','Round Stool','圆凳','Furniture'))
    cyl('Stool_seat',(0,0,.405),.215,.05,'wood',20)
    cyl('Stool_inlay',(0,0,.432),.18,.006,'wood_light',20)
    brace_z=.155
    leg_height=.392
    brace_radius=.18+(.145-.18)*(brace_z/leg_height)
    brace_nodes=[]
    for a in (pi/6,pi*5/6,pi*3/2):
        _splayed_square_leg('Stool_leg',(.18*cos(a),.18*sin(a)),
                            (.145*cos(a),.145*sin(a)),leg_height,.038,.044)
        brace_nodes.append(Vector((brace_radius*cos(a),brace_radius*sin(a),brace_z)))
    for i in range(3):
        a,b=brace_nodes[i],brace_nodes[(i+1)%3]
        toward=(b-a).normalized()
        # Each end is mortised into the inside half of a leg; no outer ring.
        beam('Stool_inner_stretcher',a+toward*.008,b-toward*.008,.020,'wood')

    roots.append(asset('B06','Armchair','扶手椅','Furniture'))
    cube('Chair_seat',(0,0,.408),(.52,.48,.044),'wood',.012)
    cube('Woven_seat_inset',(0,-.006,.433),(.42,.385,.008),'bamboo',.006)
    for x in (-.235,.235):
        for y in (-.205,.205):
            _splayed_square_leg('Chair_leg',(x*1.09,y*1.09),(x,y),.410,.046,.050,'darkwood')
        beam('Back_upright',(x,.205,.39),(x,.265,.915),.047,'darkwood')
        beam('Arm_support',(x,-.16,.43),(x,-.16,.68),.035,'wood')
        beam('Arm_rest',(x,-.235,.69),(x,.237,.72),.049,'wood')
        beam('Side_stretcher',(x,-.205,.16),(x,.205,.16),.031,'wood')
    cube('Back_crest',(0,.264,.921),(.57,.07,.057),'wood',.022)
    beam('Back_lower_rail',(-.235,.218,.51),(.235,.218,.51),.035,'wood')
    # Curved visual silhouette of the central splat, distinct from a box chair.
    verts=[(-.07,.227,.53),(.07,.227,.53),(.092,.244,.72),(.064,.254,.89),
           (-.064,.254,.89),(-.092,.244,.72),
           (-.07,.245,.53),(.07,.245,.53),(.092,.262,.72),(.064,.272,.89),
           (-.064,.272,.89),(-.092,.262,.72)]
    faces=[(0,5,4,3,2,1),(6,7,8,9,10,11)]+[(i,(i+1)%6,(i+1)%6+6,i+6) for i in range(6)]
    mesh('Curved_back_splat',verts,faces,'wood_light')
    cube('Splat_medallion',(0,.234,.752),(.06,.014,.058),'brass',.012)

    roots.append(asset('B07','Straight Service Counter','直柜台','Furniture'))
    cube('Counter_plinth',(0,0,.045),(1.96,.60,.09),'darkwood',.011)
    cube('Counter_carcass',(0,.025,.55),(1.90,.50,.95),'wood',.009)
    cube('Counter_top',(0,0,1.025),(2,.65,.05),'wood_light',.016)
    cube('Front_footrail',(0,-.342,.16),(1.86,.045,.04),'brass',.012)
    for x in (-.625,0,.625):
        _framed_panel('Counter_front',x,-.263,.55,.59,.78)
    for x in (-.96,.96):
        cube('Counter_corner_post',(x,-.24,.54),(.055,.065,.91),'darkwood',.007)

    roots.append(asset('B08','Corner Service Counter','转角柜台','Furniture'))
    # L shaped footprint leaves a usable service-side recess.
    for name,loc,size in [('Long_return',(-.225,0,.53),(.55,1,.97)),
                           ('Short_return',(.275,-.225,.53),(.45,.55,.97))]:
        cube(name,loc,size,'wood',.012)
    cube('Top_long',(-.225,0,1.025),(.55,1,.05),'wood_light',.012)
    cube('Top_return',(.275,-.225,1.025),(.45,.55,.05),'wood_light',.012)
    cube('L_plinth_long',(-.225,0,.04),(.55,1,.08),'darkwood',.005)
    cube('L_plinth_return',(.275,-.225,.04),(.45,.55,.08),'darkwood',.005)
    _framed_panel('Corner_front',0,-.501,.56,.87,.76)
    for y in (-.29,.29):
        cube('Side_inset',(-.502,y,.55),(.018,.48,.69),'darkwood',.008)

    roots.append(asset('B09','Wall Shelf','壁架','Furniture'))
    for z in (.10,.48,.86):
        cube('Shelf_board',(0,0,z),(1.10,.30,.035),'wood',.007)
    for x in (-.48,.48):
        cube('Vertical_mount',(x,.135,.47),(.048,.055,.94),'darkwood',.006)
        for z in (.085,.465,.845):
            beam('Shelf_bracket',(x,.13,z-.06),(x,-.115,z),.024,'wood')
    cube('Top_fret',(0,.132,.887),(.97,.04,.065),'wood_light',.006)

    r=asset('B10','Tea Display Cabinet','茶叶展示柜','Furniture'); roots.append(r)
    cube('Cabinet_plinth',(0,0,.065),(1.25,.40,.13),'darkwood',.014)
    for x in (-.59,.59):
        cube('Cabinet_stile',(x,0,.96),(.07,.36,1.78),'wood',.009)
    cube('Cabinet_back',(0,.165,.98),(1.15,.035,1.72),'darkwood',.004)
    for z in (.13,.58,1.02,1.43,1.84):
        cube('Display_shelf',(0,0,z),(1.20,.39,.045),'wood',.010)
    cube('Cabinet_cornice',(0,0,1.89),(1.31,.43,.065),'wood_light',.012)
    for x in (-.295,.295):
        p=pivot('Display_lower_door_hinge', (x-.272,-.212,.17))
        # Lower cabinets are doors; open upper shelves remain empty and useful.
        parts=[]
        parts.append(cube('Lower_door',(x,-.198,.355),(.553,.040,.38),'wood',.008))
        parts.append(cube('Door_inset',(x,-.224,.355),(.451,.018,.276),'darkwood',.005))
        parts.append(cyl('Door_pull',(x+.18,-.247,.36),.018,.027,'brass',10,(pi/2,0,0)))
        for ob in parts: reparent(ob,p)
    r['movable_parts']='Display_lower_door_hinge (2 hinged lower cabinet doors)'

    r=asset('B11','Low Storage Cabinet','矮储物柜','Furniture'); roots.append(r)
    cube('Storage_plinth',(0,0,.055),(1.14,.46,.11),'darkwood',.010)
    cube('Storage_back',(0,.210,.46),(1.1,.04,.76),'darkwood',.006)
    for x in (-.53,.53): cube('Storage_side',(x,0,.46),(.06,.44,.76),'wood',.008)
    cube('Storage_top',(0,0,.835),(1.20,.51,.055),'wood_light',.014)
    cube('Drawer_separator',(0,0,.646),(1.08,.44,.034),'darkwood',.005)
    cube('Base_shelf',(0,0,.145),(1.10,.45,.030),'wood',.005)
    for x in (-.265,.265):
        p=pivot('Storage_door_hinge',(x-.235,-.244,.16))
        for ob in [cube('Storage_door',(x,-.224,.385),(.509,.037,.45),'wood',.008),
                   cube('Door_recess',(x,-.25,.385),(.412,.020,.352),'darkwood',.006),
                   cyl('Round_pull',(x+.17,-.274,.44),.018,.025,'brass',10,(pi/2,0,0))]:
            reparent(ob,p)
        p=pivot('Storage_drawer_slide',(x,0,.735))
        for ob in [cube('Drawer_front',(x,-.235,.736),(.506,.041,.137),'wood',.007),
                   cube('Drawer_box',(x,.003,.711),(.455,.382,.087),'darkwood',.006),
                   cube('Drawer_handle',(x,-.274,.735),(.12,.035,.02),'brass',.007)]:
            reparent(ob,p)
    r['movable_parts']='Storage_door_hinge (2 doors), Storage_drawer_slide (2 drawers; slide toward -Y)'

    roots.append(asset('B12','Folding Screen','折屏','Furniture'))
    # Three permanently posed leaves; each frame is a distinct useful silhouette.
    for j in range(3):
        x=(j-1)*.525
        angle=0 if j==1 else (-.20 if j==0 else .20)
        hinge_x=-.2625 if j==0 else .2625 if j==2 else -.2625
        p=pivot('Screen_leaf_%d'%j,(hinge_x,0,0))
        parts=[]
        for sx in (-1,1):
            parts.append(cube('Screen_stile',(x+sx*.245,0,.85),(.036,.050,1.7),'darkwood',.006))
        for z in (.14,.57,1.65):
            parts.append(cube('Screen_rail',(x,0,z),(.51,.05,.040),'wood',.007))
        parts.append(cube('Screen_lower_panel',(x,.002,.345),(.443,.018,.37),'wood',.005))
        parts.append(cube('Ricepaper_inset',(x,.008,1.10),(.44,.012,1.04),'paper',.004))
        for k in range(4):
            parts.append(cube('Lattice_vertical',(x-.17+k*.112,-.009,1.10),(.012,.018,1.06),'wood',0))
        for z in (.70,.94,1.18,1.42):
            parts.append(cube('Lattice_horizontal',(x,-.012,z),(.44,.018,.012),'wood',0))
        for ob in parts: reparent(ob,p)
        p.rotation_euler.z=angle
    roots[-1]['movable_parts']='Screen_leaf_0, Screen_leaf_1, Screen_leaf_2 (poseable leaves)'

    roots.append(asset('E01','Teahouse Horizontal Plaque','横匾','Decoration'))
    cube('Plaque_back',(0,0,.25),(1.70,.085,.50),'darkwood',.024)
    cube('Plaque_face',(0,-.046,.25),(1.56,.012,.369),'wood',.012)
    for z in (.034,.466): cube('Plaque_gold_border',(0,-.048,z),(1.60,.016,.018),'brass',.004)
    for x in (-.791,.791): cube('Plaque_side_border',(x,-.048,.25),(.018,.016,.45),'brass',.004)
    text('Tingyu_sign','茶馆',(0,-.058,.25),.30,'paper')
    for x in (-.725,.725):
        cube('Corner_carving',(x,-.061,.25),(.035,.020,.10),'brass',.009)

    roots.append(asset('E02','Vertical Tea Sign','竖招牌','Decoration'))
    cube('Vertical_sign_body',(0,0,.48),(.35,.07,.96),'darkwood',.021)
    cube('Vertical_sign_face',(0,-.038,.48),(.286,.018,.872),'wood',.012)
    text('Qing','清',(0,-.05,.67),.225,'paper')
    text('Cha','茶',(0,-.05,.29),.225,'paper')
    for z in (.048,.912): cube('Sign_end_band',(0,-.04,z),(.31,.025,.012),'brass',.003)
    tube('Suspension', [(-.105,0,.95),(-.10,0,1.08),(.10,0,1.08),(.105,0,.95)], .009, 'darkwood')

    roots.append(asset('E03','Standing Menu Board','落地菜单牌','Decoration'))
    # Open A-frame: two real supports and a front face, readable from -Y.
    for x in (-.25,.25):
        for y in (-.24,.26):
            cube('Menu_foot',(x,y,.015),(.048,.052,.03),'darkwood',.004)
        beam('Front_menu_leg',(x,-.24,.028),(x,0,1.13),.046,'wood')
        beam('Rear_menu_leg',(x,.26,.028),(x,0,1.13),.046,'wood')
        beam('Aframe_tie',(x,-.19,.25),(x,.20,.25),.023,'darkwood')
    cube('Menu_face',(0,-.078,.705),(.51,.044,.73),'darkwood',.012)
    for z in (.359,1.051): cube('Menu_border',(0,-.104,z),(.52,.02,.024),'wood_light',.004)
    for x in (-.246,.246): cube('Menu_border',(x,-.104,.705),(.024,.02,.72),'wood_light',.004)
    text('Menu_header','清茶',(0,-.107,.87),.16,'paper')
    text('Menu_second','茶点',(0,-.107,.66),.16,'paper')
    text('Menu_welcome','欢迎入座',(0,-.107,.48),.075,'paper')

    roots.append(asset('E04','Table Menu','桌面菜单','Decoration'))
    cube('Menu_foot',(0,0,.014),(.225,.115,.028),'wood',.008)
    cube('Menu_wood_frame',(0,0,.164),(.192,.026,.29),'darkwood',.006)
    cube('Menu_paper',(0,-.017,.165),(.167,.009,.260),'paper',.003)
    text('Menu_tea','清茶',(0,-.023,.225),.058,'ink')
    text('Menu_snack','茶点',(0,-.023,.145),.058,'ink')
    text('Menu_name','听雨',(0,-.023,.065),.041,'ink')

    roots.append(asset('E05','Round Lantern','圆灯笼','Decoration'))
    _lantern('Round_lantern')
    roots.append(asset('E06','Long Lantern','长灯笼','Decoration'))
    _lantern('Long_lantern',True)

    roots.append(asset('E07','Wall Lamp','壁灯','Decoration'))
    cube('Wall_mount',(0,.083,.29),(.095,.045,.34),'darkwood',.009)
    beam('Wall_bracket',(0,.055,.36),(0,-.12,.36),.035,'brass')
    cyl('Lantern_base',(0,-.16,.065),.13,.04,'darkwood',8)
    cyl('Parchment_light',(0,-.16,.215),.11,.28,'paper',8)
    cyl('Lantern_cap',(0,-.16,.371),.145,.04,'darkwood',8)
    for a in range(8):
        angle=a*pi/4+pi/8
        beam('Lamp_upright',(.107*cos(angle),-.16+.107*sin(angle),.082),
             (.107*cos(angle),-.16+.107*sin(angle),.357),.012,'wood')
    lathe('Cap_finial',[(0,.391),(.05,.391),(.022,.442),(0,.455)],'brass',loc=(0,-.16,0),segments=8)

    roots.append(asset('E08','Gathered Cloth Curtain','布帘','Decoration'))
    # A single tall domestic curtain, gathered to one side at mid height.
    verts=[]
    rows=9; cols=12
    for back in (0,.012):
        for i in range(rows):
            t=i/(rows-1)
            width=.81-.52*math.exp(-((t-.43)/.15)**2)
            shift=(.81-width)/2
            for j in range(cols+1):
                u=j/cols
                verts.append((shift+(u-.5)*width,.027*sin(u*pi*8)+back,t*1.80+.018))
    faces=[]; side_n=rows*(cols+1)
    for i in range(rows-1):
        for j in range(cols):
            k=i*(cols+1)+j
            faces.append((k,k+cols+1,k+cols+2,k+1))
            faces.append((k+side_n+1,k+side_n+cols+2,k+side_n+cols+1,k+side_n))
    # Join sheet perimeter so reimport does not depend on double sided materials.
    perimeter=list(range(cols+1))+[i*(cols+1)+cols for i in range(1,rows)]+list(range((rows-1)*(cols+1)+cols-1,(rows-1)*(cols+1)-1,-1))+[i*(cols+1) for i in range(rows-2,0,-1)]
    for k,a in enumerate(perimeter):
        b=perimeter[(k+1)%len(perimeter)]
        faces.append((a,b,b+side_n,a+side_n))
    mesh('Pleated_curtain',verts,faces,'cloth')
    beam('Curtain_rod',(-.46,0,1.865),(.46,0,1.865),.027,'darkwood')
    tube('Cloth_tie',[(.125,-.048,.795),(.275,-.065,.77),(.405,0,.795)],.012,'brass')
    for j in range(5):
        tube('Curtain_loop',[(-.34+j*.17,0,1.815),(-.34+j*.17,-.018,1.895),(-.34+j*.17,.017,1.895),(-.34+j*.17,.022,1.815)],.005,'cloth')

    roots.append(asset('E09','Ink Bamboo Hanging Painting','挂画','Decoration'))
    cube('Painting_silk',(0,0,.55),(.58,.018,.95),'paper',.002)
    for z in (.048,1.052):
        cyl('Scroll_roller',(0,0,z),.024,.67,'darkwood',12,(0,pi/2,0))
    tube('Scroll_hanging_cord',[(-.24,0,1.064),(0,0,1.21),(.24,0,1.064)],.006,'darkwood')
    for x,h,slant in [(-.15,.75,.08),(.01,.63,-.05),(.14,.84,-.06)]:
        for k in range(4):
            z=.15+k*h/4
            beam('Ink_bamboo_stroke',(x+slant*k/4,-.016,z),(x+slant*(k+1)/4,-.016,z+h/4-.014),.012,'ink')
            if k>0:
                for s in (-1,1):
                    xx=x+slant*k/4
                    outline=[(xx,-.029,z),(xx+s*.082,-.029,z+.056),
                             (xx+s*.16,-.029,z+.036),(xx+s*.088,-.029,z+.03)]
                    vv=outline+[(vx,vy+.002,vz) for vx,vy,vz in outline]
                    mesh('Ink_leaf',vv,[(0,3,2,1),(4,5,6,7),(0,1,5,4),
                                       (1,2,6,5),(2,3,7,6),(3,0,4,7)],'ink')
    text('Painting_seal','雨',(.184,-.024,.14),.054,'red')

    roots.append(asset('E10','Paired Couplets','成对楹联','Decoration'))
    lines=['一盏清茶酬知己','半窗疏雨待故人']
    for x,line in zip((.92,-.92),lines):
        cube('Couplet_backing',(x,0,.67),(.222,.021,1.34),'darkwood',.006)
        cube('Couplet_red_paper',(x,-.014,.67),(.194,.008,1.29),'red',.002)
        for k,ch in enumerate(line):
            text('Couplet_character',ch,(x,-.021,1.145-k*.172),.135,'ink')

    roots.append(asset('E11','Abacus','算盘','Decoration'))
    for x in (-.205,.205): cube('Abacus_side',(x,0,.026),(.026,.235,.052),'darkwood',.006)
    for y in (-.108,.108): cube('Abacus_rail',(0,y,.026),(.435,.025,.052),'wood',.005)
    cube('Heaven_earth_bar',(0,.037,.026),(.415,.018,.037),'wood_light',.004)
    for k in range(9):
        x=-.172+k*.043
        _rod('Abacus_wire',(x,-.10,.03),(x,.10,.03),.0035,'brass')
        for y in (-.078,-.056,-.034,-.012,.072):
            # Squashed faceted beads; separate beads remain in one asset.
            ob=lathe('Abacus_bead',[(0,0),(.018,.004),(.018,.014),(0,.018)],
                     'darkwood',segments=6)
            # Lathe axis normally Z; rotate about its local origin to Y.
            ob.location=(x,y+.009,.032)
            ob.rotation_euler.x=pi/2

    roots.append(asset('E12','String of Copper Coins','铜钱串','Decoration'))
    tube('Coin_cord',[(-.025,.02,.01),(.00,.005,.16),(-.012,0,.34),(.013,.003,.51),(0,0,.69)],.006,'red')
    for k in range(6):
        z=.11+k*.087; x=.008*sin(k*2)
        verts=[]
        for y in (-.008,.008):
            for i in range(16):
                a=i*pi/8; verts.append((x+.056*cos(a),y,z+.056*sin(a)))
            # square hole sampled at same angular positions for clean rings
            for i in range(16):
                a=i*pi/8; d=.017/max(abs(cos(a)),abs(sin(a)))
                verts.append((x+d*cos(a),y,z+d*sin(a)))
        faces=[]
        for i in range(16):
            j=(i+1)%16
            faces.extend([(i,j,16+j,16+i),(32+i,48+i,48+j,32+j),
                          (i,32+i,32+j,j),(16+i,16+j,48+j,48+i)])
        mesh('Square_hole_coin',verts,faces,'brass')
    for s in (-1,1): beam('Red_tassel',(s*.017,0,.01),(s*.006,0,.10),.010,'red')

    roots.append(asset('E13','Brush and Ink Set','笔墨组合','Decoration'))
    cube('Writing_board',(0,0,.012),(.39,.29,.024),'wood',.008)
    cube('Inkstone_outer',(.065,.025,.043),(.16,.19,.048),'charcoal',.023)
    cube('Ink_well',(.065,.035,.068),(.105,.118,.005),'ink',.019)
    cube('Ink_stick',(.071,.037,.084),(.035,.116,.021),'charcoal',.003)
    cube('Stick_emboss',(.071,.01,.096),(.015,.038,.003),'brass',.002)
    lathe('Brush_rest',[(0,0),(.027,0),(.038,.009),(.027,.025),(0,.028)],'celadon',(-.115,.065,.024),12)
    beam('Brush_bamboo',(-.145,-.115,.039),(-.10,.115,.078),.010,'bamboo')
    beam('Brush_ferrule',(-.145,-.115,.039),(-.153,-.151,.033),.012,'darkwood')
    mesh('Brush_tip',[(-.158,-.17,.03),(-.16,-.149,.031),(-.151,-.149,.040),(-.148,-.149,.030)],[(0,1,2),(0,2,3),(0,3,1),(1,3,2)],'ink')

    roots.append(asset('E14','Stack of Stitched Books','书卷堆','Decoration'))
    for i,(x,y,w,d) in enumerate([(0,0,.31,.23),(.015,-.006,.28,.215),(-.006,.013,.30,.22)]):
        z=.013+i*.045
        cube('Book_pages',(x,y,z+.018),(w-.012,d-.012,.025),'paper',.003)
        for dz in (0,.036): cube('Book_cover',(x,y,z+dz),(w,d,.007),'celadon' if i==1 else 'darkwood',.003)
        cube('Book_spine',(x-w/2+.009,y,z+.018),(.018,d,.036),'cloth',.004)
        for yy in (-.065,0,.065):
            cube('Stitched_thread',(x-w/2+.03,y+yy,z+.041),(.045,.004,.004),'paper',.001)
        cube('Book_label',(x+w*.23,y,z+.042),(.045,.14,.002),'paper',.001)

    roots.append(asset('E15','Celadon Flower Vase','花瓶','Decoration'))
    lathe('Celadon_vase',[(0,0),(.069,0),(.073,.014),(.10,.05),(.118,.14),
                          (.105,.22),(.05,.30),(.041,.35),(.049,.373),(.049,.387),
                          (.037,.387),(.032,.36),(.037,.302),(.090,.21),(.103,.14),(.083,.055),(.054,.022),(0,.022)],'celadon',segments=20)
    lathe('Vase_foot_ring',[(.063,.008),(.076,.008),(.076,.020),(.065,.025),(.063,.008)],'brass',segments=20)

    roots.append(asset('E16','Potted Plant','盆栽','Decoration'))
    lathe('Plant_pot',[(0,0),(.115,0),(.121,.022),(.16,.19),(.169,.20),(.17,.224),
                       (.146,.224),(.14,.192),(.104,.023),(0,.023)],'celadon',segments=16)
    cyl('Pot_soil',(0,0,.194),.139,.011,'tea',16)
    for k in range(6):
        a=k*2.399
        h=.32+(k%3)*.10
        end=(.11*cos(a),.11*sin(a),.2+h)
        beam('Plant_stem',(0,0,.20),end,.009,'bamboo')
        for j in range(3):
            t=.45+j*.24
            p=(end[0]*t,end[1]*t,.2+h*t)
            aa=a+(-.5 if j%2 else .8)
            _leaf('Plant_leaf',p,(cos(aa),sin(aa),.16),.19,.048)

    roots.append(asset('E17','Bamboo Cluster','竹丛','Decoration'))
    for k,(x,y,h,lean) in enumerate([(-.23,.02,1.75,(-.16,.01)),(.04,.07,2.1,(.05,.04)),
                                     (.24,-.015,1.83,(.15,-.03)),(-.08,-.15,1.52,(-.06,-.10))]):
        _bamboo_stem('Bamboo_%d'%k,x,y,h,.020,lean)
    # A modest root/soil clump makes this a self contained ground planting asset.
    lathe('Earth_root_clump',[(0,0),(.31,0),(.36,.027),(.29,.045),(0,.045)],'tea',segments=12)
    # Align the lowest geometry to the root plane, including wall-hung props.
    # Only root children move: door/drawer subhierarchies retain their pivots.
    bpy.context.view_layer.update()
    for r in roots:
        obs=ASSETS[r['asset_id']]['objects']
        lo=min((o.matrix_world @ Vector(v)).z for o in obs if o.type=='MESH' for v in o.bound_box)
        if abs(lo)>1e-6:
            for o in obs:
                if o.parent==r: o.location.z-=lo
    bpy.context.view_layer.update()
    return roots

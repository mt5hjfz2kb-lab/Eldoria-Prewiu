"""Offline route checks; these are not a substitute for the ordinary WebGL player."""
import unittest
from journey_route import Route

class Player:
    def __init__(self):
        self.frame=dict(stone=1132,wood=0,march='idle',revision=20,selected='quarry-valoria')
        self.save=dict(QuarryRemaining=50,ChapterProgress=dict(GatheredStone=700))
        self.logs=[];self.records=[]
    def log(self,kind,payload):self.logs.append((kind,payload))
    def record(self,label):self.records.append(label)

class Fixture(Route):
    def __init__(self,delta=10,credit=True):
        super().__init__(Player());self.delta=delta;self.credit=credit;self.renewals=0;self.clicked=0
    def fresh_frame(self):pass
    def close_panel(self):self.frame['selected']=''
    def select(self,id):self.frame['selected']=id
    def story(self):pass
    def action(self):
        self.clicked+=1
        self.frame['revision']+=1
        self.frame['stone']+=self.delta
        if self.credit:self.p.save['ChapterProgress']['GatheredStone']+=self.delta
        self.p.save['QuarryRemaining']=0
    def wait(self,condition,label,seconds=30):
        if label.startswith('ordinary node renewal'):
            self.renewals+=1;self.p.save['QuarryRemaining']=5200;self.delta=700
        if not condition():raise TimeoutError(label)

class StockTests(unittest.TestCase):
    def test_partial_return_then_renewed_node(self):
        f=Fixture();f.stock('stone',1200)
        self.assertEqual(f.clicked,2)
        self.assertEqual(f.renewals,1)
        self.assertEqual(f.frame['stone'],1842)
        self.assertEqual([x[1]['gathered'] for x in f.p.logs if x[0]=='resource-return-observed'],[10,700])
        self.assertEqual([x[0] for x in f.p.logs if x[0] in ('resource-depleted','resource-renewal-observed')],
                         ['resource-depleted','resource-renewal-observed'])
    def test_passive_balance_is_not_a_gather_return(self):
        f=Fixture(delta=700,credit=False)
        with self.assertRaises(TimeoutError):f.stock('stone',1200)
        self.assertEqual(f.p.records,['resource-return-incomplete-stone'])
    def test_already_funded(self):
        f=Fixture();f.stock('stone',1000)
        self.assertEqual(f.clicked,0)

class PickFixture(Route):
    def __init__(self,fail_twice=False):
        super().__init__(Player())
        self.frame.update(selected='',inWorld=True,narrative=False,width=390,height=844,
            camera=dict(x=0,y=0,z=0,zoom=64),
            hotspots=[dict(id='forest-valoria',x=196,y=415,visible=True)])
        self.p.save.update(ForestRemaining=900,WorldResourceLocations=[
            dict(TargetId='forest-valoria',Generation=2,X=20,Y=0,Z=40)])
        self.p.frame_serial=0
        self.fail_twice=fail_twice
        self.inputs=[];self.views=[]
        self.p.click=self.click
    def fresh_frame(self):self.p.frame_serial+=1
    def view(self,world):
        self.views.append(world);self.frame['inWorld']=world
        self.frame['selected']=''
        if len(self.views)>1 and world:
            self.frame['hotspots'][0]['x']=205
    def click(self,x,y):
        self.inputs.append((x,y))
        if len(self.inputs)>1 and not self.fail_twice:self.frame['selected']='forest-valoria'
    def wait(self,condition,label,seconds=30):
        if not condition():raise TimeoutError(label)

class RenewablePickTests(unittest.TestCase):
    def test_reentry_uses_new_projection_and_real_selection(self):
        f=PickFixture()
        f.select('forest-valoria')
        self.assertEqual(f.inputs,[(196,429),(205,429)])
        self.assertEqual(f.views,[True,False,True])
        self.assertEqual(f.frame['selected'],'forest-valoria')
        self.assertEqual(f.p.records,['resource-pick-miss-forest-valoria-20'])
        self.assertEqual([x[0] for x in f.p.logs],
            ['resource-pick-attempt','resource-pick-miss','resource-pick-attempt','resource-pick-confirmed'])

    def test_repeated_real_pick_failure_remains_failure(self):
        f=PickFixture(fail_twice=True)
        with self.assertRaises(TimeoutError):f.select('forest-valoria')
        self.assertEqual(len(f.inputs),2)
        self.assertEqual(f.views,[True,False,True])
        self.assertEqual(f.frame['selected'],'')
        self.assertFalse(any(x[0]=='resource-pick-confirmed' for x in f.p.logs))

class PanFixture(PickFixture):
    def __init__(self, fail=False):
        super().__init__()
        self.frame['hotspots'][0].update(x=195,y=80)
        self.fail=fail;self.drags=[];self.p.drag=self.drag
    def drag(self,*gesture):
        self.drags.append(gesture)
        if len(self.drags)>1 and not self.fail:
            self.frame['hotspots'][0]['y']=415
    def click(self,x,y):
        self.inputs.append((x,y));self.frame['selected']='forest-valoria'

class PanRecoveryTests(unittest.TestCase):
    def test_stalled_pan_recovers_with_central_drag(self):
        f=PanFixture();f.select('forest-valoria')
        self.assertEqual(len(f.drags),2)
        self.assertEqual(f.drags[1],(195,555,195,295))
        self.assertEqual(f.inputs,[(195,429)])
        self.assertEqual(f.frame['selected'],'forest-valoria')
    def test_persistent_pan_stall_fails_closed(self):
        f=PanFixture(fail=True)
        with self.assertRaisesRegex(RuntimeError,'Camera pan failed'):f.select('forest-valoria')
        self.assertEqual(len(f.drags),3)
        self.assertEqual(f.views,[True,False,True]);self.assertEqual(f.inputs,[])

if __name__=='__main__':unittest.main()

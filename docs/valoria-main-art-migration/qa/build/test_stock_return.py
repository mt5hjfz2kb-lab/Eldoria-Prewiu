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
        self.assertEqual([x[1]['gathered'] for x in f.p.logs],[10,700])
    def test_passive_balance_is_not_a_gather_return(self):
        f=Fixture(delta=700,credit=False)
        with self.assertRaises(TimeoutError):f.stock('stone',1200)
        self.assertEqual(f.p.records,['resource-return-incomplete-stone'])
    def test_already_funded(self):
        f=Fixture();f.stock('stone',1000)
        self.assertEqual(f.clicked,0)

if __name__=='__main__':unittest.main()

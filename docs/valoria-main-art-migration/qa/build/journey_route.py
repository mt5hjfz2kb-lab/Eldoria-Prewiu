"""Replay observed production inputs from a fresh save. All predicates read the game."""
import base64
import hashlib
import json
import os
import math
import time
import zlib
from pathlib import Path

ANCHORS=json.loads(Path(__file__).with_name('journey-anchors.json').read_text())
WORLD={'forest-valoria','quarry-valoria','corrupt-scout','engendro-valoria','meat-valoria','hunt-wolf','hunt-boar','fissure-valoria','ash-stalker-valoria'}
LABELS={'meat-valoria','hunt-wolf','hunt-boar','fissure-valoria','ash-stalker-valoria'}
RENEWABLE={'forest-valoria','quarry-valoria'}

LYRA_CEREMONY_FRAME_SHA256='2b85931a5ad60c3e695685519b3833449fd3003a7c925555028a8f835de42364'
LYRA_CEREMONY_FRAME='1795966294284215100-navigation-incomplete.png'


def ceremony_reference(output):
    candidates=[output/LYRA_CEREMONY_FRAME]
    if os.environ.get('VALORIA_LYRA_CEREMONY_FRAME'):
        candidates.append(Path(os.environ['VALORIA_LYRA_CEREMONY_FRAME']))
    for candidate in candidates:
        if candidate.is_file() and candidate.stat().st_size<4_000_000:
            data=candidate.read_bytes()
            if hashlib.sha256(data).hexdigest()==LYRA_CEREMONY_FRAME_SHA256:
                return data
    return None


# Word boxes in the authenticated 390x844 Windows frame from run 46273369162.
# Compare local text edges so a change in the illustration cannot generate a tap.
CEREMONY_TEXT_EDGES="""async ([reference, observation]) => {
    async function pixels(png) {
        const image = new Image();
        image.src = 'data:image/png;base64,' + png;
        await image.decode();
        if (image.width !== 390 || image.height !== 844) return null;
        const canvas = document.createElement('canvas');
        canvas.width = image.width; canvas.height = image.height;
        const ctx = canvas.getContext('2d', {willReadFrequently:true});
        ctx.drawImage(image,0,0);
        return ctx.getImageData(0,0,canvas.width,canvas.height).data;
    }
    const [a,b] = await Promise.all([pixels(reference),pixels(observation)]);
    if (!a || !b) return [];
    function luminance(image,i) {
        return (image[i]*.299 + image[i+1]*.587 + image[i+2]*.114);
    }
    function score([x,y,w,h]) {
        let cross=0, energyA=0, energyB=0;
        for (let row=y;row<y+h;row++) for (let col=x;col<x+w;col++) {
            const i=4*(390*row+col);
            for (const offset of [4,390*4]) {
                const da=luminance(a,i+offset)-luminance(a,i);
                const db=luminance(b,i+offset)-luminance(b,i);
                cross+=da*db; energyA+=da*da; energyB+=db*db;
            }
        }
        return energyA && energyB ? cross/Math.sqrt(energyA*energyB) : 0;
    }
    return [[68,229,210,16],[98,553,193,21],[91,616,207,21]].map(score);
}"""


# Text signatures from authenticated candidate evidence 66db51b8253fed1d3812ef400b74110d41d736178dfa96a05e5193070d85c7df.
BASTION_TEXT = (
    ((49,155,201,174), "eNrtlNEWgyAMQ7n//9M7ng3BNqmbzjf6oAVy0gChra1Y8XCASvfhZy6h6DPzj8RLQZQgx+oyHUM0ChCb03t0RL70dV2GFsV1QvRnXZMwqEQbIk50YXUZfxWnZHRJImmE73QNE22J9xCF0QSRhMTy9T1SooTdZVG5QLvjL0pUvhxrnvLFXtBVP6OwjH+P/Poe6756+MZuGG9StA48UYZET759OaV9pZ9JQOV2P+DZ7YYoQkgMK1Y8ES8miwE0"),
    ((149,697,243,713), "eNrlk9sOgDAIQ9v//2lNXKAFMfPRyMsWLmejY8DXjaeV3bVwuS43PQDNzCVYQYxKRjlvKkvA7iE5xs+9pFPqbVmBRke7QYUrHRMdE51b9MUNvRqdXXf3bdBBFzzL7+gi3CR7oXOisylDacJmZtI9tax0OD2nVpuY8HKZiS6Dg3KOy65TrvNehxj+bJ6eTddX9R9K/zmP9EjnI/0P9rbhA7KMATA="),
)

# Bastion II donor ceremony from authenticated WebGL artifact 15942699147.
# Three independent text regions; do not broaden to Bastion V without real evidence.
BASTION_II_DONOR_TEXT = (
    ((64,156,185,173), "eNrtk0EKACAIBJv/f7prIGmmRlB7CQRbd7LWvp4Qao3xJHgxCQO5W5PxYDtRMkDEeO2NJxGlMQoN4lkpRI1W5/Rybf4sc08QPPGGkK3lJL5uVAfOagA0"),
    ((80,577,309,597), "eNrtlksOwCAIRH33v3S3fgajVm20zKbVJsCDIWkILtc94sMw7CrwZkjkC8OZJkGyAXI84kGT/IVdx3McCkn8KDaXtmWi5Wt0yEKL48SdREBiQWJXR6VxFmTW1/mQSRlUIEMbpE5GS6dZZ1c9v3eQhD7IwlQLdhIDUgJRmC25UmYQq4oaIlP/Vlwul8vVqweuJACo"),
    ((143,696,247,713), "eNrtkskOgDAIRHn//9MeXMIy1NabSUmqtFgewpht+59xPnl2WFwheJ2k27dDOXZ+zKViPpg5LHIiiPym4Zjk+FzkklQQXbcAyXZEX6Rg5qNBO1A+K+jKoWpEcqBH1wbQCbadoqqZEQfNcRKQskRdodPZAET7t7wNHpkaPU6IY9r2rQ8HytsAjg=="),
)

def bastion_ceremony_scores(path, patterns=BASTION_TEXT):
    from PIL import Image
    with Image.open(path) as image:
        if image.size!=(390,844): return []
        gray=image.convert("L")
        scores=[]
        for (x0,y0,x1,y1),encoded in patterns:
            expected=zlib.decompress(base64.b64decode(encoded))
            candidates=[]
            for dx in (-1,0,1):
                for dy in (-1,0,1):
                    observed=bytes(int(v>=195) for v in gray.crop((x0+dx,y0+dy,x1+dx,y1+dy)).getdata())
                    overlap=sum(a and b for a,b in zip(expected,observed))
                    candidates.append(2*overlap/max(1,sum(expected)+sum(observed)))
            scores.append(max(candidates))
        return scores


def project(frame,target):
    for p in frame['hotspots']:
        if p['id']==target:return p['x'],frame['height']-p['y']
    basis=ANCHORS['world' if frame['inWorld'] else 'city']
    pos=basis['targets'][target]
    cam=frame['camera']
    delta=[pos[k]-cam[k] for k in 'xyz']
    px,py=[sum(a*b for a,b in zip(row,delta))*frame['height']/(2*cam['zoom']) for row in basis['rotation']]
    return frame['width']/2+px,frame['height']/2-py

def project_stoneworks(frame,attempt=0):
    # The original B5 site has a BoxCollider centered 3 units above its
    # base, size 11 x 6 x 10. Project interior points, not the ground anchor.
    if frame['inWorld'] or frame['bastion']!=5:
        raise ValueError('Stoneworks projection requires the original city at V')
    offsets=((0,3,0),(0,4.5,0),(2,3,0),(-2,3,0),(0,1.5,0))
    anchor=ANCHORS['city']['targets']['stoneworks']; cam=frame['camera']
    dx,dy,dz=offsets[attempt]
    delta=[anchor[k]+v-cam[k] for k,v in zip('xyz',(dx,dy,dz))]
    px,py=[sum(a*b for a,b in zip(row,delta))*frame['height']/(2*cam['zoom']) for row in ANCHORS['city']['rotation']]
    return frame['width']/2+px,frame['height']/2-py

V_REWARDS={'c5-stoneworks','c5-stone','c5-army','c5-rare'}

class Route:
    def __init__(self,player):
        self.p=player

    @property
    def frame(self):return self.p.frame

    def wait(self,condition,label,seconds=30):
        self.p.wait(condition,label,seconds)

    def action(self):
        self.p.click(312,669)

    def march_point(self,key):
        f=self.frame
        panel=f.get('management') or {}
        if panel.get('destination')!='March' or f.get('narrative'):
            return None
        width,height=f['width'],f['height']
        control=(f.get('controls') or {}).get(key) or {}
        if not control.get('enabled'):
            return None
        x,y=control.get('x'),control.get('y')
        if not all(isinstance(v,(int,float)) and math.isfinite(v) for v in (x,y)):
            return None
        if not (0<x<width and 0<y<height):
            return None
        bounds=panel.get('bounds')
        if bounds:
            left,bottom,right,top=bounds
            if not (left<=x/width<=right and bottom<=y/height<=top):
                return None
        return x,height-y

    def press_march(self,key,label,condition=None):
        p=self.p
        try:
            self.fresh_frame()
            p.record(label+'-before')
            self.fresh_frame()
            self.wait(lambda:self.march_point(key) is not None,'visible march '+key)
            point=self.march_point(key)
            p.log('march-control',{'control':key,'point':point,'revision':self.frame['revision']})
            p.click(*point)
            if condition:
                self.wait(condition,label)
        except TimeoutError:
            p.log('march-incomplete',{'control':key,'observed':(self.frame.get('controls') or {}).get(key),
                                      'panel':self.frame.get('management'),'revision':self.frame.get('revision')})
            p.record(label+'-incomplete')
            raise

    def leave_march(self):
        self.press_march('close','close-march',lambda:(self.frame.get('management') or {}).get('destination')!='March')

    def fresh_frame(self):
        observed=self.p.frame_serial
        self.wait(lambda:self.p.frame_serial>observed,'fresh Unity telemetry',30)

    def story(self):
        seen_at_start='fissure-closed' in self.p.save['ChapterProgress']['SeenNarrative']
        for _ in range(20):
            if not self.frame['narrative']:
                # Completing the fissure story opens Lyra's canonical recruitment
                # portrait. Close the visible card at its measured 390x844 control.
                if not seen_at_start and 'fissure-closed' in self.p.save['ChapterProgress']['SeenNarrative']:
                    self.p.record('lyra-recruitment-portrait')
                    self.p.click(346,38)
                    self.fresh_frame()
                return
            self.p.click(270,780)
            # The final Continue and Explore occupy overlapping touch areas.
            # Consume a new Unity observation before another narrative press.
            self.fresh_frame()
        raise RuntimeError('Narrative remained after 20 visible advances')

    def context_close_point(self,selected):
        f=self.frame
        if not selected or f.get('selected')!=selected or f.get('contextCloseSelection')!=selected:
            return None
        if f.get('narrative') or (f.get('management') or {}).get('destination'):
            return None
        if (f.get('width'),f.get('height'))!=(390,844):
            return None
        c=(f.get('controls') or {}).get('contextClose') or {}
        if c.get('enabled') is not True:
            return None
        x,y=c.get('x'),c.get('y')
        if not all(type(v) in (int,float) and math.isfinite(v) for v in (x,y)):
            return None
        if not (0<x<f['width'] and 0<y<f['height']):
            return None
        return x,f['height']-y

    def close_panel(self):
        self.story()
        for attempt in range(2):
            if not self.frame['selected']:break
            self.fresh_frame()
            selected=self.frame['selected']
            if not selected:break
            dynamic_close=os.environ.get('VALORIA_QA_INTEGRATED_NAME_LAYOUT')=='1'
            clicked=False
            try:
                if dynamic_close:
                    self.wait(lambda:self.context_close_point(selected) is not None,'visible context close '+selected,8 if not attempt else 30)
                    point=self.context_close_point(selected)
                    self.p.log('context-close-control',{'selected':selected,'point':point,'revision':self.frame['revision']})
                    self.p.click(*point)
                    clicked=True
                else:
                    # Historical Council player retains its original measured click.
                    self.p.click(350,460)
                self.wait(lambda:self.frame['selected']!=selected,'close '+selected,8 if not attempt else 30)
            except TimeoutError:
                if dynamic_close:
                    f=self.frame
                    self.p.log('context-close-timeout',dict(
                        attempt=attempt+1,clicked=clicked,expected=selected,
                        selected=f.get('selected'),inWorld=f.get('inWorld'),
                        narrative=f.get('narrative'),treasureOpen=f.get('treasureOpen'),
                        management=(f.get('management') or {}).get('destination'),
                        width=f.get('width'),height=f.get('height'),
                        contextCloseSelection=f.get('contextCloseSelection'),
                        reason=f.get('contextCloseReason'),
                        control=(f.get('controls') or {}).get('contextClose'),
                        frameSerial=getattr(self.p,'frame_serial',None),
                        revision=f.get('revision')))
                if attempt:
                    self.p.record('context-close-incomplete')
                    raise
        if self.frame['selected']:
            raise RuntimeError('Another context remained after closing the visible panel')
        self.story()

    def navbar(self,destination):
        # The 390x844 footer centers only the unlocked buttons. This journey
        # first uses it after constructing the sawmill, when Explore is shown.
        f=self.frame
        if (f['width'],f['height'])!=(390,844) or not f['sawmill']:
            raise RuntimeError('Unexpected viewport or early navigation state')
        buttons=['kingdom','resources']
        seen=self.p.save['ChapterProgress']['SeenNarrative']
        if f['bastion']>=2 and f['barracks'] and 'march-preparation' in seen:
            buttons.append('army')
        buttons.append('explore')
        if self.p.save['ChapterThree']['LyraRecruited']:
            buttons.append('heroes')
        # Main's measured portrait slots, including the verified early Explore tap.
        slots={3:(121,195,266),4:(84,158,232,306),5:(48,121,195,269,342)}
        self.p.click(slots[len(buttons)][buttons.index(destination)],760)

    def close_lyra_ceremony(self):
        f=self.frame
        chapter=self.p.save.get('ChapterThree') or {}
        mail=(self.p.save.get('Mailbox') or {}).get('Messages') or []
        if ((f['width'],f['height'])!=(390,844) or not f['inWorld'] or
                f['bastion']!=3 or f['objective']!='b3.complete' or f['narrative'] or
                f['selected'] or f['march']!='idle' or not chapter.get('FissureClosed') or
                not chapter.get('LyraRecruited') or
                not any(m and m.get('EventId')=='milestone:hero:lyra' and m.get('Type')=='hero-unlocked' for m in mail)):
            return False
        reference=ceremony_reference(self.p.out)
        self.p.record('lyra-ceremony-check')
        if reference is None:
            self.p.log('lyra-ceremony-match',{'matched':False,'reason':'private reference unavailable'})
            return False
        observed=max(self.p.out.glob('*-lyra-ceremony-check.png')).read_bytes()
        scores=self.p.page.evaluate(CEREMONY_TEXT_EDGES,[
            base64.b64encode(image).decode('ascii') for image in (reference,observed)])
        matched=len(scores)==3 and min(scores)>=.80
        self.p.log('lyra-ceremony-match',{'matched':matched,'textEdgeScores':scores,
            'referenceSha256':LYRA_CEREMONY_FRAME_SHA256})
        if matched:
            # DailyTreasurePanel.Close tributes, 48x48 with an 8px inset
            # inside the centered 366x700 NarrativeTheatreFrame.
            self.p.click(346,104)
            self.fresh_frame()
        return matched

    def close_bastion_ceremony(self):
        f=self.frame
        level=f['bastion']
        mail=(self.p.save.get('Mailbox') or {}).get('Messages') or []
        if ((f['width'],f['height'])!=(390,844) or level not in (2,5) or
                f['inWorld'] or f['narrative'] or f['selected'] or f['march']!='idle' or
                not any(m and m.get('EventId')==f'milestone:bastion:{level}' and
                        m.get('Type')=='milestone-bastion' for m in mail)):
            return False
        self.p.record('bastion-ceremony-check')
        observed=max(self.p.out.glob('*-bastion-ceremony-check.png'))
        scores=bastion_ceremony_scores(observed)
        matched=len(scores)==2 and min(scores)>=.80
        donor_scores=[]
        if not matched and level==2:
            donor_scores=bastion_ceremony_scores(observed,BASTION_II_DONOR_TEXT)
            matched=len(donor_scores)==3 and min(donor_scores)>=.80
        self.p.log('bastion-ceremony-match',{'matched':matched,'textScores':scores,
            'donorTextScores':donor_scores})
        if matched:
            self.p.click(195,705)
            self.fresh_frame()
        return matched

    def view(self,world):
        self.close_panel()
        if self.frame['inWorld']==world:return
        for attempt in range(2):
            self.fresh_frame()
            if self.frame['inWorld']==world:break
            self.close_panel()
            if self.frame['inWorld']==world:break
            if (self.frame.get('management') or {}).get('destination'):
                raise RuntimeError('Management screen covers the navigation row')
            label='explore' if world else 'kingdom'
            self.p.log('navigate',{'destination':label,'attempt':attempt+1,'revision':self.frame['revision']})
            self.navbar(label)
            try:
                self.wait(lambda:self.frame['inWorld']==world,'enter world' if world else 'return to city',25 if not attempt else 75)
                break
            except TimeoutError:
                if not attempt and world:
                    self.close_bastion_ceremony()
                if not attempt and not world:
                    self.close_lyra_ceremony()
                if attempt:
                    self.p.record('navigation-incomplete')
                    raise
        self.close_panel()

    def resource_observation(self,id):
        # Record the canonical saved generation and the actual projected
        # hotspot together. A positive balance does not prove a live collider.
        locations=self.p.save.get('WorldResourceLocations') or []
        remaining='ForestRemaining' if id=='forest-valoria' else 'QuarryRemaining'
        return dict(target=id,revision=self.frame.get('revision'),
            remaining=self.p.save.get(remaining),
            site=next((x for x in locations if x and x.get('TargetId')==id),None),
            hotspot=next((x for x in self.frame.get('hotspots',[]) if x['id']==id),None),
            camera=self.frame.get('camera'),inWorld=self.frame.get('inWorld'),
            selected=self.frame.get('selected'),
            frameSerial=getattr(self.p,'frame_serial',None))

    def select(self,id):
        accepted={id,'upgrade-barracks'} if id=='barracks' else {id}
        if self.frame['selected'] in accepted:return
        self.view(id in WORLD)
        last=None
        wheel_attempts=0
        reset_view=False
        alternate_pan=False
        stoneworks_attempt=0
        for _ in range(50):
            if id in RENEWABLE:
                # The resource presentation refreshes on its own .25s timer;
                # use an observation newer than the last input before projecting.
                self.fresh_frame()
            # A chapter can reveal another narrative mid-pan. Finish it before
            # using coordinates from the newly exposed world or city.
            if self.frame['narrative']:
                self.story()
                last=None
                continue
            x,y=project_stoneworks(self.frame,stoneworks_attempt) if id=="stoneworks" else project(self.frame,id)
            if self.frame['inWorld'] and max(abs(x-195),abs(y-422))>1600 and wheel_attempts<8:
                self.p.page.mouse.move(*self.p.canvas_point(195,410))
                self.p.page.mouse.wheel(0,1200)
                self.p.log('wheel',[195,410,1200]);self.p.page.wait_for_timeout(1200)
                wheel_attempts+=1
                continue
            if 27<x<361 and 145<y<662:
                if id in RENEWABLE:
                    self.p.log('resource-pick-attempt',dict(observation=self.resource_observation(id),
                        point=[round(x),round(y)],afterReentry=reset_view))
                if id=='stoneworks':
                    self.p.log('stoneworks-projection',dict(attempt=stoneworks_attempt,point=[round(x),round(y)],
                        camera=self.frame['camera'],revision=self.frame['revision']))
                self.p.click(round(x),round(y))
                if not self.frame['selected'] and not self.frame['narrative'] and id in LABELS:
                    self.p.click(round(x),round(y-34))
                try:
                    self.wait(lambda:self.frame['selected'] in accepted or self.frame['narrative'] or
                        (id=='stoneworks' and bool(self.frame['selected'])),'select '+id,8 if id=='stoneworks' else 30)
                except TimeoutError:
                    if id=='stoneworks':
                        self.p.record('stoneworks-miss-'+str(self.frame['revision']))
                        if stoneworks_attempt>=4:raise
                        stoneworks_attempt+=1
                        self.fresh_frame();last=None
                        continue
                    if id in RENEWABLE:
                        self.p.log('resource-pick-miss',dict(observation=self.resource_observation(id),
                            attempted=[round(x),round(y)],afterReentry=reset_view))
                        self.p.record('resource-pick-miss-'+id+'-'+str(self.frame['revision']))
                    if (id not in LABELS and id not in RENEWABLE) or reset_view:raise
                    # A previously focused node leaves a different world camera.
                    # Re-enter through the same visible controls to restore Main's
                    # canonical near view, then project the same entity again.
                    reset_view=True
                    self.view(False)
                    self.view(True)
                    wheel_attempts=0
                    last=None
                    continue
                if self.frame['selected'] in accepted:
                    if id in RENEWABLE:
                        self.p.log('resource-pick-confirmed',self.resource_observation(id))
                    return
                if id=='stoneworks' and self.frame['selected']:
                    self.p.record('stoneworks-wrong-target-'+str(self.frame['revision']))
                    raise RuntimeError('Original city ray selected another entity: '+str(self.frame['selected']))
                last=None
                continue
            if last and math.dist(last,(x,y))<3:
                if id not in RENEWABLE or not self.frame['inWorld']:
                    raise RuntimeError('Camera pan failed for '+id)
                self.p.log('resource-pan-stalled',dict(observation=self.resource_observation(id),
                    projected=[x,y],previous=list(last),alternate=alternate_pan,afterReentry=reset_view))
                self.p.record('resource-pan-stalled-'+id+'-'+str(self.frame['revision']))
                if not alternate_pan:
                    alternate_pan=True
                elif not reset_view:
                    reset_view=True
                    self.view(False);self.view(True)
                    wheel_attempts=0;last=None
                    continue
                else:
                    raise RuntimeError('Camera pan failed for '+id)
            last=(x,y)
            dx=int(max(-265,min(265,195-x)));dy=int(max(-420,min(420,415-y)))
            start=(55 if dx>=0 else 335,185 if dy>=0 else 620)
            if alternate_pan and id in RENEWABLE:
                # Avoid the edges of the HUD and keep both ends in the
                # unobstructed central map. This is still a genuine drag.
                dx=int(max(-130,min(130,dx)));dy=int(max(-260,min(260,dy)))
                start=(195,275 if dy>=0 else 555)
            if id in RENEWABLE:
                self.p.log('resource-pan-attempt',dict(observation=self.resource_observation(id),
                    projected=[x,y],gesture=[*start,start[0]+dx,start[1]+dy],alternate=alternate_pan))
            self.p.drag(*start,start[0]+dx,start[1]+dy)
            if id in RENEWABLE:
                self.fresh_frame()
                self.p.log('resource-pan-result',self.resource_observation(id))
        raise RuntimeError('Could not frame '+id)

    def stock(self,key,amount):
        id={'wood':'forest-valoria','stone':'quarry-valoria'}[key]
        remaining={'wood':'ForestRemaining','stone':'QuarryRemaining'}[key]
        gathered={'wood':'GatheredWood','stone':'GatheredStone'}[key]
        def total():return self.p.save['ChapterProgress'][gathered]
        for _ in range(15):
            self.fresh_frame()
            if self.frame[key]>=amount:return
            if self.p.save[remaining]<=0:
                # A depleted target can move when renewed. Do not retain its
                # stale selection or use an old camera anchor for a new node.
                self.close_panel()
                self.p.log('resource-depleted',self.resource_observation(id))
                self.wait(lambda:self.p.save[remaining]>0 or self.frame[key]>=amount,
                          'ordinary node renewal '+key,390)
                if self.frame[key]>=amount:return
                # Save renewal and the scene's .25s synchronization are
                # distinct observations. Do not click the old projected
                # collider center as soon as the saved resource is positive.
                self.fresh_frame()
                self.fresh_frame()
                self.p.log('resource-renewal-observed',self.resource_observation(id))
                if self.frame[key]>=amount:return
                if self.p.save[remaining]<=0:continue
            self.select(id)
            self.fresh_frame()
            if self.frame[key]>=amount:return
            if self.p.save[remaining]<=0:continue
            if self.frame['march']!='idle':
                self.wait(lambda:self.frame['march']=='idle','prior ordinary march return',115)
                self.fresh_frame()
                if self.frame[key]>=amount:return
                if self.p.save[remaining]<=0:continue
            quantity=self.p.save[remaining]
            previous=self.frame[key]
            cumulative=total()
            revision=self.frame['revision']
            self.action()
            # Main credits the actual pending quantity on return, including
            # the last few units of a depleted site. A stale estimate of the
            # node or a fixed 36-unit floor must not define a successful return.
            # Require positive canonical cumulative gathering AND balance credit
            # after this actual player click; passive production cannot pass.
            try:
                self.wait(lambda:total()>cumulative and
                          self.frame[key]>=previous+(total()-cumulative) and
                          self.frame['revision']>revision and self.frame['march']=='idle',
                          'resource return '+key,115)
            except TimeoutError:
                self.p.log('resource-return-incomplete',dict(target=id,before=previous,
                    after=self.frame[key],nodeBefore=quantity,nodeAfter=self.p.save[remaining],
                    gatheredBefore=cumulative,gatheredAfter=total(),revisionBefore=revision,
                    revisionAfter=self.frame['revision'],march=self.frame['march']))
                self.p.record('resource-return-incomplete-'+key)
                raise
            self.p.log('resource-return-observed',dict(target=id,before=previous,
                after=self.frame[key],nodeBefore=quantity,nodeAfter=self.p.save[remaining],
                gathered=total()-cumulative,revisionBefore=revision,
                revisionAfter=self.frame['revision']))
            self.story()
        raise RuntimeError('Resource floor still unmet '+key)

    def building(self,id,get_level,required):
        while get_level()<required:
            old=get_level()
            self.select(id)
            if not self.frame['busy']:self.action()
            self.wait(lambda:get_level()>old,id+' level '+str(old+1),75)
            self.p.record(id+'-'+str(get_level()))
            self.story()

    def upgrade(self,level,wood,stone):
        if self.frame['bastion']>=level:return
        if not self.p.save.get('BastionUpgradeCompletesUtcTicks'):
            self.stock('wood',wood);self.stock('stone',stone)
            self.view(False)
            self.navbar('kingdom');self.wait(lambda:self.frame['selected']=='bastion','kingdom opens Bastion')
            self.action()
        self.wait(lambda:self.frame['bastion']>=level,'complete Bastion '+str(level),600)
        self.p.record('bastion-'+str(level))
        self.story()

    def tour(self,stop):
        p=self.p;f=self.frame
        if stop=='council':
            if f['bastion']!=4 or p.save['ChapterThree']['DevelopmentPriority']:
                raise ValueError('Separate council test requires an existing IV save with the priority pending')
            return 'IV_SELECTOR_CHOICE_OBSERVED' if self.council() else 'IV_PRIORITY_REQUIRES_REVIEW'
        if not p.save.get('PlayerName'):
            p.enter_name()
        self.story()
        if f['bastion']==1:
            if not f['sawmill']:
                self.select('sawmill');self.action();self.wait(lambda:f['sawmill']==1,'sawmill construction')
                p.record('sawmill-1')
            if stop=='sawmill':return 'PARTIAL_SAWMILL'
            if not p.save.get('BastionUpgradeCompletesUtcTicks'):
                self.stock('wood',1250);self.stock('stone',850)
                if not f['scout']:
                    self.select('corrupt-scout');self.action();self.wait(lambda:f['scout'],'scout victory',120)
            self.upgrade(2,450,300)
        if stop=='ii' and f['bastion']==2:return 'PARTIAL_BASTION_II'
        if f['bastion']==2 and not p.save.get('BastionUpgradeCompletesUtcTicks'):
            if not f['barracks']:
                self.stock('wood',1200 if stop=='v' else 580);self.stock('stone',900 if stop=='v' else 360)
                self.building('barracks',lambda:f['barracks'],1)
            if f['trained']<20:
                if not p.save.get('RecruitmentCompletesUtcTicks'):
                    self.select('barracks')
                    if f['selected']!='barracks':raise RuntimeError('Training input unavailable on selected barracks')
                    self.action()
                    self.wait(lambda:p.save.get('RecruitmentCompletesUtcTicks',0)>0,'training timer started')
                self.wait(lambda:f['trained']>=20,'ordinary training timer',720)
                p.record('trained-20');self.story()
            if stop=='v':self.prepare_second_company()
            self.stock('wood',1250);self.stock('stone',1500)
            self.building('sawmill',lambda:f['sawmill'],2)
            self.building('barracks',lambda:f['barracks'],2)
            if not f['configured']:
                self.view(False);self.navbar('army')
                self.wait(lambda:(f.get('management') or {}).get('destination')=='March','open march composition for formation')
                self.press_march('primary','confirm-formation',lambda:f['configured'] and p.save.get('MarchConfigured'))
                p.record('army-confirmed')
                self.leave_march()
                self.story()
            if not f['engendro']:
                self.select('engendro-valoria');self.action()
                self.wait(lambda:f['engendro'],'Engendro victory',120)
                p.record('engendro-victory')
        if f['bastion']==2:self.upgrade(3,650,500)
        if stop=='iii' and f['bastion']==3:return 'PARTIAL_BASTION_III'
        if f['bastion']==3 and not p.save.get('BastionUpgradeCompletesUtcTicks'):
            def chapter(key):return (p.save.get('ChapterThree') or {}).get(key)
            self.building('granary',lambda:chapter('GranaryLevel') or 0,2)
            if f['objective']=='b3.food':
                self.select('meat-valoria');self.action();self.wait(lambda:f['objective']!='b3.food','food return',90)
            for idx,id in enumerate(('hunt-wolf','hunt-boar'),1):
                if (chapter('Hunts') or 0)<idx:
                    self.select(id);self.action()
                    self.wait(lambda:(chapter('Hunts') or 0)>=idx and f['march']=='idle','hunt '+id,100)
            if not chapter('FissureExplored') and not chapter('InvestigationEndsUtcTicks'):
                self.select('fissure-valoria');self.action();self.wait(lambda:chapter('InvestigationEndsUtcTicks'),'investigation started')
            if min(f['sawmill'],f['barracks'],chapter('GranaryLevel') or 0)<3:
                self.stock('wood',1650);self.stock('stone',1600)
            self.building('sawmill',lambda:f['sawmill'],3)
            self.building('barracks',lambda:f['barracks'],3)
            self.building('granary',lambda:chapter('GranaryLevel') or 0,3)
            self.wait(lambda:chapter('FissureExplored'),'ordinary investigation timer',1350)
            if not chapter('LyraContacted'):
                self.select('fissure-valoria');self.action()
                self.wait(lambda:f['narrative'],'visible Lyra encounter')
                self.story()
                self.wait(lambda:chapter('LyraContacted'),'Lyra contact after conversation')
            if not chapter('FissureClosed'):
                self.select('fissure-valoria');self.action()
                self.wait(lambda:chapter('FissureClosed') and chapter('LyraRecruited') and f['march']=='idle','Fissure and return',120)
                p.record('lyra-recruited');self.story()
        if f['bastion']==3:self.upgrade(4,850,700)
        self.story()
        if stop=='v':return self.final_chapter()
        if f['bastion']==4 and f['objective']=='b4.priority':
            self.view(False);self.navbar('kingdom');self.wait(lambda:f['selected']=='bastion','open IV from kingdom')
            p.record('iv-kingdom');self.action();p.page.wait_for_timeout(1800)
            self.close_panel();p.click(100,110);p.record('iv-objective')
            if f['objective']=='b4.priority' and not (p.save.get('ChapterThree') or {}).get('DevelopmentPriority') and not f['busy']:
                return 'IV_PRIORITY_REQUIRES_REVIEW'
        return 'UNCLASSIFIED_PROGRESSION'

    def prepare_second_company(self):
        # The first build leaves the live recruitment offer on the selected
        # barracks. A later tap on its built model opens the upgrade sheet.
        p=self.p
        if self.frame['trained']>=40:return
        if not p.save.get('RecruitmentCompletesUtcTicks'):
            if self.frame['selected']!='barracks' or self.frame['busy']:
                raise RuntimeError('Ordinary recruitment offer unavailable on the current barracks sheet')
            if self.frame['wood']<400 or self.frame['stone']<240:
                raise RuntimeError('Insufficient funds for the normal second 20-archer offer')
            p.record('ii-second-recruitment-offer')
            self.action()
            self.wait(lambda:p.save.get('RecruitmentCompletesUtcTicks',0)>0,'second real training queue')
        self.wait(lambda:self.frame['trained']>=40,'second training completion',720)
        p.record('trained-40')
        self.story()

    def council(self):
        p=self.p;f=self.frame
        self.view(False)
        p.click(100,110)  # Observed center of the independent Vigilia chapter tablet.
        try:
            self.wait(lambda:(f.get('management') or {}).get('destination')=='Building:bastion',
                      'visible Bastion IV council',20)
        except TimeoutError:
            p.record('iv-selector-unavailable')
            return False
        x0,y0,x1,y1=f['management']['bounds']
        if not (0<=x0<x1<=1 and 0<=y0<y1<=1):
            raise ValueError('Council bounds outside the viewport')
        # Canonical utility: 315 units high. The production row center is
        # detail top 68 + choices top 52 + half the 44-unit row.
        x=round((x0+x1)*f['width']/2)
        y=round((1-y1+(y1-y0)*142/315)*f['height'])
        p.record('iv-council-open')
        p.click(x,y)
        self.wait(lambda:p.save['ChapterThree']['DevelopmentPriority']=='production','visible production priority')
        p.record('iv-production-chosen')
        self.story()
        return True

    def food(self,minimum):
        p=self.p
        if p.save['Resources']['Food']>=minimum:return
        self.select('meat-valoria')
        self.action()
        self.wait(lambda:p.save['Resources']['Food']>=minimum and self.frame['march']=='idle','collect food',180)
        self.story()

    def two_heroes(self):
        p=self.p
        if p.save.get('PreparedHeroId')=='aldric+lyra':return
        self.view(False)
        self.navbar('army')
        self.wait(lambda:self.frame.get('management',{}).get('destination')=='March','open march composition')
        if 'supportHero' in self.frame['controls'] or os.environ.get('VALORIA_QA_INTEGRATED_NAME_LAYOUT')=='1':
            self.press_march('supportHero','select-support-hero')
        else:
            # The archived player predates slot telemetry. State 129 records this input.
            p.record('historical-support-hero-before')
            p.click(195,301)
        self.press_march('primary','confirm-two-heroes',lambda:p.save.get('PreparedHeroId')=='aldric+lyra')
        p.record('v-confirmed-heroes')
        self.leave_march()

    def final_chapter(self):
        p=self.p;f=self.frame
        if f['bastion']==4:
            if not p.save['ChapterThree']['DevelopmentPriority'] and not self.council():
                return 'IV_PRIORITY_REQUIRES_REVIEW'
            self.food(500)
            if not p.save.get('BastionUpgradeCompletesUtcTicks'):
                self.stock('wood',1100);self.stock('stone',900)
                self.view(False);self.navbar('kingdom')
                self.wait(lambda:f['selected']=='bastion','Bastion V upgrade sheet')
                self.action()
                self.wait(lambda:p.save['BastionUpgradeCompletesUtcTicks']>0,'paid V timer started')
                p.record('v-construction')
            self.wait(lambda:f['bastion']==5,'complete ordinary V construction',720)
            p.record('bastion-5');self.story()
        if f['bastion']!=5:raise RuntimeError('Unexpected tier entering chapter V')
        if not p.save['ChapterThree']['StoneworksLevel']:
            self.food(200);self.stock('wood',500)
            self.building('stoneworks',lambda:p.save['ChapterThree']['StoneworksLevel'],1)
        self.story()
        rewards=lambda:set(p.save['ChapterProgress']['GrantedRewards'])
        if 'c5-stone' not in rewards():self.stock('stone',1200)
        if 'c5-army' not in rewards():
            p.record('v-army-incomplete')
            return 'V_ARMY_REQUIRES_REVIEW'
        if not p.save['ChapterThree']['AshStalkerDefeated']:
            self.two_heroes();self.select('ash-stalker-valoria')
            p.record('v-rare-selected')
            self.action()
            self.wait(lambda:f['march']!='idle' or p.save['ChapterThree']['AshStalkerDefeated'],'rare expedition dispatched')
            self.wait(lambda:f['march']=='idle','rare expedition return',180)
            report=p.save['LastBattleReport']
            if not (report['TargetId']=='ash-stalker-valoria' and report['Won'] and
                    report['RewardFood']==120 and report['RewardStone']==110):
                raise RuntimeError('Actual rare battle did not produce the expected victory report')
            p.record('v-rare-victory')
        self.story();self.view(False)
        self.wait(lambda:f['objective']=='b5.complete' and V_REWARDS<=rewards(),'all available chapter V objectives')
        for id,level in [('sawmill',lambda:f['sawmill']),('barracks',lambda:f['barracks']),
                         ('granary',lambda:p.save['ChapterThree']['GranaryLevel']),
                         ('stoneworks',lambda:p.save['ChapterThree']['StoneworksLevel'])]:
            while level()<5:
                current=level()
                if id=='stoneworks' and current==4 and f['objective']=='b5.complete':
                    # All V objectives and the other buildings are already done.
                    # Use Main's normal passive production instead of a redundant world pan.
                    self.view(False)
                    self.wait(lambda:f['wood']>=480 and f['stone']>=312,'ordinary passive final quarry funds',1000)
                else:
                    self.stock('wood',(140 if id=='barracks' else 120)*current)
                    self.stock('stone',(90 if id=='barracks' else 78)*current)
                self.building(id,level,current+1)
        self.view(False)
        p.record('v-objectives-complete')
        return 'V_OBJECTIVES_COMPLETE'

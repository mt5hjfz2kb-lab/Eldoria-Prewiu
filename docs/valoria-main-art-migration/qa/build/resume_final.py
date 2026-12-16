"""Resume the real late-V checkpoint from the authenticated ordinary input trace."""
from datetime import datetime
import json

RUN_FINAL=46290583737
ARTIFACT_FINAL=15322346676
ARCHIVE_FINAL='0655562af727f823e176f4d1833c54003ed7d409fd52dead240e6bc42b691867'
MEMBERS_FINAL='ff52a8e3a79c9eccd2fd399aacae41b7e83768f6f92ff8288b1299c96806814a'
FINAL_LABELS=('stoneworks-1','v-confirmed-heroes','v-rare-selected','v-rare-victory','sawmill-4','sawmill-5','barracks-4','barracks-5','granary-4','granary-5','stoneworks-2','stoneworks-3','stoneworks-4')
REWARDS={'c5-stoneworks','c5-stone','c5-army','c5-rare'}


def verify_archive(z):
    from resume_receipts import SOURCE, DELIVERY, RAW, ORIGIN, RUN_V, ARCHIVE_V, MEMBER_HASHES, member_map, verify_browser, read, require, sha, small_png
    j='ordinary-journey/'
    names=z.namelist(); members=member_map(RUN_FINAL)
    require(len(names)==len(set(names)) and set(names)==set(members),'Late V archive roster differs')
    # Authenticate every byte, including receipts which are not displayed.
    for name in names:
        data=z.read(name)
        require((len(data),sha(data))==tuple(members[name]),'Late V member differs: '+name)
    route=read(z.read(j+'receipt.json')); origin=read(z.read(j+'resume-origin.json'))
    require((route['source'],route['packageIdentity'],route['origin'],route['stageRequested'],route['status'],route['error'])==
        (SOURCE,DELIVERY,ORIGIN,'v','INCOMPLETE','Camera pan failed for quarry-valoria'),'Unexpected late V endpoint')
    require((origin['previousRun'],origin['previousArchiveSha256'],origin['memberManifestSha256'])==
        (RUN_V,ARCHIVE_V,MEMBER_HASHES[RUN_V]),'Incorrect V ancestor')
    prior=member_map(RUN_V); raw=z.read(j+'events.ndjson'); length,digest=prior[j+'events.ndjson']
    require(sha(raw[:length])==digest==origin['previousEventsSha256'],'Inherited event prefix differs')
    require(sha(z.read(j+'prior-incomplete-receipt.json'))==prior[j+'receipt.json'][1],'Inherited endpoint differs')
    events=[json.loads(line) for line in raw.splitlines()]; stamps=[datetime.fromisoformat(e['utc']) for e in events]
    require(stamps==sorted(stamps) and events[0]['kind']=='start' and events[0]['payload']['bastion']==1,'Broken input history')
    appended=[json.loads(line) for line in raw[length:].splitlines()]
    reopened=read(z.read(j+'observed-reopen.json'))
    require(appended[0]['kind']=='start' and appended[0]['payload']==reopened['observedBeforeInput'],'Missing V pre-input reopening proof')
    rows=[e['payload'] for e in events if e['kind']=='evidence']
    require(tuple(r['label'] for r in rows)==tuple(origin['milestones'])+FINAL_LABELS,'Unexpected late V milestones')
    files={j+'events.ndjson'}
    for row in rows:
        name=j+row['image']; state=row['state']
        small_png(z,name,row['sha256']);files.add(name)
        require(state['clock']=='SystemClock' and state['timeScale']==1,'Nonordinary clock')
        if name in prior:require(sha(z.read(name))==prior[name][1],'Inherited screenshot differs')
        else:require(state['bastion']==5,'Unexpected tier')
    require(next(r for r in rows if r['label']=='v-rare-victory')['state']['objective']=='b5.complete','No final chapter victory')
    last=rows[-1]['state']
    require((last['bastion'],last['objective'],last['revision'],last['selected'],last['march'])==(5,'b5.complete',3065,'stoneworks','idle'),'Wrong last observed milestone')
    require(events[-1]['kind']=='drag' and events[-1]['payload']==[55,620,55,200],'Wrong terminal drag')
    require(sha(z.read('manifest.json'))==DELIVERY and sha(z.read('raw-manifest.json'))==RAW,'Wrong player')
    manifest=read(z.read('manifest.json'))
    for folder,engine in (('browser','chromium'),('webkit','webkit')):
        seen,_=verify_browser(z,folder,engine,manifest['packageBytes']);files|=seen
        require(all(sha(z.read(n))==prior[n][1] for n in seen),'Inherited browser evidence differs')
    return last,rows,files


def check_closed(value, proof, prior_route, events):
    from read_closed_save import utc_ticks
    from resume_receipts import require
    chapter=value['ChapterThree'];last=proof['lastObserved'];wallet=value['Resources']
    require((value['PlayerName'],value['BastionLevel'],value['SawmillLevel'],value['BarracksLevel'],chapter['GranaryLevel'],chapter['StoneworksLevel'],chapter['DevelopmentPriority'],chapter['LyraRecruited'],chapter['AshStalkerDefeated'],value['ChapterProgress']['TrainedArchers'],value['March']['Phase'])==
        ('Valoria QA',5,5,5,5,4,'production',True,True,40,'idle'),'Late V closed save progression mismatch')
    require(REWARDS<=set(value['ChapterProgress']['GrantedRewards']),'V reward ledger differs')
    require(not any(value[k] for k in ('BuildingCompletesUtcTicks','BastionUpgradeCompletesUtcTicks','RecruitmentCompletesUtcTicks')) and not chapter['InvestigationEndsUtcTicks'],'Pending task at late V closure')
    stamp=next(e['utc'] for e in events if e['kind']=='evidence' and e['payload']['label']=='stoneworks-4')
    lo,hi=utc_ticks(stamp),utc_ticks(prior_route['ended'])
    require(0<=value['Revision']-last['revision']<=(hi-lo)//10_000_000+20 and lo-20_000_000<=chapter['EconomyUtcTicks']<=hi,'Closed endpoint outside observed interval')
    require(wallet['Wood']>=last['wood'] and wallet['Stone']>=last['stone'],'Resource regression after last upgrade')
    # Gathering occurred after the last captured milestone. This is the measured
    # closed endpoint, not a reconstructed final telemetry frame. Exact economic
    # replay is performed from these native bytes to the reopened live snapshot.
    return False

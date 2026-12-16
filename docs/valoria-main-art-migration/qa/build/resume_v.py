"""Authenticated continuation of the retained, ordinary-input tier V checkpoint.
No save is created or edited by this module; native state is checked separately
before the first gameplay input, using the existing closed-profile observer.
"""
from datetime import datetime
import ast
import json
from pathlib import Path
import shutil
import tempfile
import resume_final

RUN_V = 46284645647
ARTIFACT_V = 15319304545
ARCHIVE_V = '0864860ab82bb52f4fbbe260b4addf08230d0219589e7f806e44510a866e4161'
MEMBERS_V = '2a88d664bb00e93c32c5e8bddea39e9ba530f18a0ab93862f1ad955484e01635'


def verify_archive(z):
    from resume_receipts import (SOURCE, DELIVERY, RAW, ORIGIN, RUN_III, ARCHIVE_III,
        MEMBER_HASHES, TIERS_III, member_map, verify_browser, read, require, sha, small_png)
    names = z.namelist()
    require(len(names) == len(set(names)) and set(names) == set(member_map(RUN_V)), 'Unexpected V archive roster')
    j = 'ordinary-journey/'
    route = read(z.read(j+'receipt.json'))
    require((route['status'],route['source'],route['origin'],route['packageIdentity'],route['stageRequested']) ==
            ('INCOMPLETE',SOURCE,ORIGIN,DELIVERY,'v'), 'Unexpected V journey identity')
    require(route['error'].startswith('select stoneworks {'), 'Wrong V stopping point')
    last = ast.literal_eval(route['error'].removeprefix('select stoneworks '))
    require((last['bastion'],last['objective'],last['selected'],last['march'],last['revision'],last['wood'],last['stone'],
             last['trained'],last['clock'],last['timeScale'],last['width'],last['height'],last['narrative']) ==
            (5,'b5.stoneworks','','idle',2392,1051,432,40,'SystemClock',1,390,844,False), 'Unexpected V final state')
    origin = read(z.read(j+'resume-origin.json'))
    require((origin['previousRun'],origin['previousArtifact'],origin['previousArchiveSha256'],origin['memberManifestSha256']) ==
            (RUN_III,15317023994,ARCHIVE_III,MEMBER_HASHES[RUN_III]), 'Incorrect V ancestor')
    original = member_map(RUN_III)
    raw = z.read(j+'events.ndjson')
    length, prefix = original[j+'events.ndjson']
    require(sha(raw[:length]) == prefix == origin['previousEventsSha256'], 'Inherited input sequence differs')
    require(sha(z.read(j+'prior-incomplete-receipt.json')) == original[j+'receipt.json'][1], 'Inherited receipt differs')
    events = [json.loads(l) for l in raw.splitlines()]
    stamps = [datetime.fromisoformat(e['utc']) for e in events]
    require(stamps == sorted(stamps) and events[0]['kind'] == 'start' and events[0]['payload']['bastion'] == 1,
            'Broken original journey ordering')
    appended = [json.loads(l) for l in raw[length:].splitlines()]
    reopened = read(z.read(j+'observed-reopen.json'))
    require(appended[0]['kind'] == 'start' and appended[0]['payload'] == reopened['observedBeforeInput'], 'Missing III reopening proof')
    tiers = dict(TIERS_III, **{'bastion-4':4,'iv-council-open':4,'iv-production-chosen':4,'v-construction':4,'bastion-5':5})
    rows = [e['payload'] for e in events if e['kind'] == 'evidence']
    require(tuple(r['label'] for r in rows) == tuple(tiers), 'Unexpected V milestone sequence')
    files = {j+'events.ndjson'}
    for row in rows:
        name = j+row['image']; label = row['label']; state = row['state']
        require(state['bastion'] == tiers[label] and state['clock'] == 'SystemClock' and state['timeScale'] == 1,
                'Invalid real-time milestone '+label)
        small_png(z,name,row['sha256']); files.add(name)
        if label in TIERS_III:
            require(sha(z.read(name)) == original[name][1], 'Inherited screenshot differs '+name)
    require(events[-1]['kind']=='click' and events[-1]['payload']['point']==[266,540] and
            events[-1]['payload']['revisionBefore']==2364, 'Unexpected final ordinary input')
    require(sha(z.read('manifest.json')) == DELIVERY and sha(z.read('raw-manifest.json')) == RAW, 'Wrong private package')
    manifest = read(z.read('manifest.json'))
    for folder, engine in (('browser','chromium'),('webkit','webkit')):
        observed,_ = verify_browser(z,folder,engine,manifest['packageBytes']); files |= observed
        require(all(sha(z.read(name)) == original[name][1] for name in observed), 'Inherited browser evidence differs')
    return last, rows, files


def prepare(archive, source, delivery, previous_sha256, previous_run, out, state, copy_receipt):
    from resume_receipts import (SOURCE, ORIGIN, DELIVERY, RAW, authenticated_archive, verify_closed_copy,
                                 file_sha, read, require, sha, record)
    final=previous_run==resume_final.RUN_FINAL
    expected_run,expected_archive,expected_artifact,expected_members=(resume_final.RUN_FINAL,resume_final.ARCHIVE_FINAL,resume_final.ARTIFACT_FINAL,resume_final.MEMBERS_FINAL) if final else (RUN_V,ARCHIVE_V,ARTIFACT_V,MEMBERS_V)
    require((source,previous_sha256,previous_run)==(SOURCE,expected_archive,expected_run),'Wrong V source or archive')
    require(not out.exists() or (out.is_dir() and not any(out.iterdir())), 'Occupied V evidence destination')
    roots=[p.resolve() for p in (out,state,delivery)]
    require(len(set(roots))==3 and not any(a.is_relative_to(b) for a in roots for b in roots if a!=b),'Overlapping private roots')
    verify_closed_copy(state,copy_receipt)
    require(file_sha(delivery/'manifest.json')==DELIVERY and file_sha(delivery/'raw-manifest.json')==RAW,'Local package changed')
    identity=read((state/'identity.json').read_bytes()); ledger_bytes=(state/'journey-origin.json').read_bytes(); ledger=read(ledger_bytes)
    require(identity==dict(source=SOURCE,origin=ORIGIN,packageIdentity=DELIVERY) and ledger['identity']==identity and ledger['startedUnnamed'] is True,'Wrong retained private origin')
    with authenticated_archive(archive,expected_run) as z:
        last, rows, files = resume_final.verify_archive(z) if final else verify_archive(z)
        require(set(ledger['milestones'])=={r['label'] for r in rows}, 'Private ledger differs from V event history')
        for row in rows:
            cp=ledger['milestones'][row['label']]
            require(cp['sha256']==row['sha256'] and cp['tier']==row['state']['bastion'],'Private milestone differs')
        j='ordinary-journey/'; history=j+f'history/{expected_run}/'
        proof=dict(previousRun=expected_run,previousArtifact=expected_artifact,previousArchiveSha256=expected_archive,
            memberManifestSha256=expected_members,source=SOURCE,origin=ORIGIN,packageIdentity=DELIVERY,rawPackageIdentity=RAW,
            physicalIphone=False,playerName='Valoria QA',lastObserved=last,
            milestones=[r['label'] for r in rows],previousEventsSha256=sha(z.read(j+'events.ndjson')),
            previousJourneyReceiptSha256=sha(z.read(j+'receipt.json')),copiedLedgerSha256=sha(ledger_bytes),
            closedCheckpointCopySha256=file_sha(copy_receipt))
        out.parent.mkdir(exist_ok=True,parents=True)
        with tempfile.TemporaryDirectory(dir=out.parent) as tmp:
            stage=Path(tmp)/'evidence'
            def put(name,data):
                dest=stage/name;dest.parent.mkdir(exist_ok=True,parents=True);dest.write_bytes(data)
            for name in sorted(files):put(name,z.read(name))
            for name in z.namelist():
                if name.startswith(j+'history/'):put(name,z.read(name))
            for name in ('resume-origin.json','observed-reopen.json','prior-incomplete-receipt.json','closed-save-evidence.json'):
                put(history+name,z.read(j+name))
            put(history+'checkpoint-copy.json',z.read('checkpoint-copy.json'))
            put(j+'prior-incomplete-receipt.json',z.read(j+'receipt.json'))
            record(stage/j/'resume-origin.json',proof)
            if out.exists():out.rmdir()
            stage.rename(out)


def check_closed_v(value, observed, prior_route, events):
    """Accept the actual V profile, not a fabricated progress fixture."""
    from read_closed_save import utc_ticks
    from resume_receipts import require
    chapter=value['ChapterThree']; last=observed['lastObserved']; wallet=value['Resources']
    require((value['PlayerName'],value['BastionLevel'],value['SawmillLevel'],value['BarracksLevel'],
             chapter['GranaryLevel'],chapter['StoneworksLevel'],chapter['DevelopmentPriority'],
             chapter['LyraRecruited'],value['ChapterProgress']['TrainedArchers'],value['March']['Phase'])==
            ('Valoria QA',5,3,3,3,0,'production',True,40,'idle'),'Retained V save has different actual progression')
    require(not any(value[k] for k in ('BuildingCompletesUtcTicks','BastionUpgradeCompletesUtcTicks','RecruitmentCompletesUtcTicks'))
            and not chapter['InvestigationEndsUtcTicks'],'Unsettled V task')
    require(events[-1]['kind']=='click' and events[-1]['payload']['point']==[266,540],'Wrong terminal input')
    lo,hi=utc_ticks(events[-1]['utc']),utc_ticks(prior_route['ended'])
    delta=value['Revision']-last['revision']
    require(0<=delta<=((hi-lo)//10_000_000+2) and wallet['Stone']==last['stone'] and
            last['wood']<=wallet['Wood']<=last['wood']+((hi-lo)*360000//10_000_000//1_000_000)+2 and
            lo<=chapter['EconomyUtcTicks']<=hi,'Retained V durable endpoint outside observed terminal interval')
    return (value['Revision'],wallet['Wood'],wallet['Stone'])==(last['revision'],last['wood'],last['stone'])

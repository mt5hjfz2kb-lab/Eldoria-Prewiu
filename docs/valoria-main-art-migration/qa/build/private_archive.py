"""Authenticate one fixed Actions artifact and stream its signed download without forwarding credentials."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import sys
import time
import urllib.error
import urllib.parse
import urllib.request


ARTIFACTS={
    "council":(15310183432,46259971429,8689169,"4f33c5cb6020f002f3f8026bc68ad78bc3d3e9a637889fd8c34d02ef34dc4bc3",
               "75d8aececb98a07f82664ad372b2e7c57c83eaa8"),
    "council-iii":(15317023994,46273369162,19316718,"2a9301c24eea8201e1c1f09021dc39c6ac09480a4d279379c0b8a3b445d628a4",
                   "fada4e9e673e0e01939a959e9ef1606a65af91ab"),
    "council-v":(15319304545,46284645647,22781378,"0864860ab82bb52f4fbbe260b4addf08230d0219589e7f806e44510a866e4161",
                 "9abc4e746deb6482874bc8375215fa53c1773970"),
    "council-final":(15322346676,46290583737,31809316,"0655562af727f823e176f4d1833c54003ed7d409fd52dead240e6bc42b691867",
                     "c31f90cd463596806736f7fcd53d9a571671663c"),
    "original":(14041881312,43428539668,480127184,"6cd0be1f1894ac470302e84dd131b89f07360f399bb3ee078c669e3249c2957f",None),
}
REPOSITORY="mt5hjfz2kb-lab/Eldoria-Prewiu"


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self,*args):
        return None


def fetch(kind,dest,token):
    artifact,run,size,sha,head=ARTIFACTS[kind]
    dest.parent.mkdir(exist_ok=True,parents=True)
    if dest.exists():
        raise ValueError("Refuse occupied archive path")
    opener=urllib.request.build_opener(NoRedirect)
    endpoint=f"https://api.github.com/repos/{REPOSITORY}/actions/artifacts/{artifact}"
    headers={"Authorization":"Bearer "+token,"Accept":"application/vnd.github+json","X-GitHub-Api-Version":"2022-11-28","User-Agent":"Eldoria-private-archive"}
    def api(url):return opener.open(urllib.request.Request(url,headers=headers),timeout=45)
    with api(endpoint+"?check="+str(time.time_ns())) as response:
        meta=json.load(response)
    if ((meta["id"],meta["workflow_run"]["id"],meta["size_in_bytes"],meta["expired"])!=(artifact,run,size,False)
            or head and meta["workflow_run"]["head_sha"]!=head
            or meta.get("digest") not in ((None,"sha256:"+sha) if kind=="original" else ("sha256:"+sha,))):
        raise ValueError("Private archive identity mismatch")
    partial=dest.with_suffix(".part")
    if partial.exists():
        raise ValueError("Refuse occupied partial archive")
    try:
        try:
            response=api(endpoint+"/zip?request="+str(time.time_ns()))
        except urllib.error.HTTPError as redirect:
            if redirect.code not in (301,302,303,307,308):
                raise
            link=redirect.headers["Location"]
            redirect.close()
            target=urllib.parse.urlsplit(link)
            if target.scheme!="https" or not target.hostname or target.username is not None or target.password is not None:
                raise ValueError("Invalid HTTPS redirect")
            # The signed blob receives no repository bearer or GitHub API headers.
            response=urllib.request.urlopen(urllib.request.Request(link,headers={"User-Agent":"Eldoria-private-archive"}),timeout=180)
        with response, partial.open("xb") as out:
            actual=hashlib.sha256();received=0
            while chunk:=response.read(1024*1024):
                received+=len(chunk)
                if received>size:raise ValueError("Archive exceeds verified size")
                actual.update(chunk);out.write(chunk)
        if received!=size or actual.hexdigest()!=sha:
            raise ValueError("Archive bytes differ from authenticated original")
        partial.rename(dest)
        return True
    except (OSError,ValueError) as error:
        # URLs may be signed; print only failure class/status. The workflow independently
        # downloads every member via the official action and authenticates that complete set.
        print(f"Using verified member transport ({type(error).__name__}, HTTP {getattr(error,'code',None)})")
        return False
    finally:
        partial.unlink(missing_ok=True)


def main():
    p=argparse.ArgumentParser()
    p.add_argument("kind",choices=ARTIFACTS)
    p.add_argument("destination",type=Path)
    args=p.parse_args()
    raw=fetch(args.kind,args.destination,os.environ["READ_TOKEN"])
    with open(os.environ["GITHUB_OUTPUT"],"a",encoding="utf-8") as f:
        print("raw="+str(raw).lower(),file=f)


if __name__=="__main__":
    try:main()
    except Exception as e:
        print(f"Artifact metadata verification failed ({type(e).__name__}, HTTP {getattr(e,'code',None)})",file=sys.stderr)
        sys.exit(1)

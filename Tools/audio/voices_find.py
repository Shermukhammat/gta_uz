# voices_find.py get <folder for the big files> <folder of recordings>     fetches the recordings that voices.py uses
# voices_find.py find <folder for the big files> "<regular expression>"     which sentences are there? for new lines
# Source: Mozilla Common Voice 22, Uzbek (CC0-1.0), a copy on huggingface.co. Volunteers read single sentences there. Nobody tries to find out who they are:
# a person is only a number here, so that one voice in the game stays one voice. 5 GB, so look first whether the finished files in Audio/Voices will do.
import sys, os, re, csv, glob, json, tarfile, subprocess, collections, urllib.request
BASE = 'https://huggingface.co/datasets/fsicoli/common_voice_22_0/resolve/main/'; PARTS = dict(train=2, dev=1, test=1, other=4)
csv.field_size_limit(10 ** 9)

def fetch(path, to):
    """Whole files only: many small requests are refused after a while."""
    if not os.path.exists(to): subprocess.run(['curl', '-sSfL', '-A', 'sound-search/1.0', '-C', '-', '-o', to + '.part', BASE + path], check=True); os.rename(to + '.part', to)
    return to

def sentences(d):
    rows = {}
    for s in ('train', 'dev', 'test', 'other', 'validated'):
        for r in csv.DictReader(open(fetch(f'transcript/uz/{s}.tsv', f'{d}/{s}.tsv'), encoding='utf-8'), delimiter='\t', quoting=csv.QUOTE_NONE):
            if r['path'] not in rows: rows[r['path']] = (r['sentence'], r.get('gender') or '?', r['client_id'][:5])
    return rows

def wanted():
    """The clip numbers in the table of voices.py."""
    return sorted(set(int(n) for n in re.findall(r'\b(2[89]\d{6}|30\d{6})\b', open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'voices.py')).read())))

if __name__ == '__main__':
    what, big = sys.argv[1:3]; os.makedirs(big, exist_ok=True)
    if what == 'find':
        by = collections.defaultdict(list)
        for p, (s, g, who) in sentences(big).items():
            if len(s) < 60 and re.search(sys.argv[3], s, re.I): by[s].append(f'{re.sub("[^0-9]", "", p)}:{g[:1]}:{who}')
        for s in sorted(by, key=len)[:80]: print(s, '|', *by[s][:6])
    else:
        out = sys.argv[3]; os.makedirs(out, exist_ok=True); need = {f'common_voice_uz_{n}.mp3' for n in wanted()}; need -= {os.path.basename(f)[:-4] + '.mp3' for f in glob.glob(out + '/*.wav')}; print(len(need), 'recordings to get')
        for s, n in PARTS.items():
            for k in range(n):
                if not need: break
                with tarfile.open(fetch(f'audio/uz/{s}/uz_{s}_{k}.tar', f'{big}/uz_{s}_{k}.tar'), 'r:') as t:
                    for m in t:
                        name = os.path.basename(m.name)
                        if name not in need: continue
                        subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-i', 'pipe:0', '-ac', '1', '-ar', '48000', '-c:a', 'pcm_f32le', f'{out}/{name[:-4]}.wav'], input=t.extractfile(m).read(), check=True); need.discard(name)
        print('missing:', sorted(need) or 'nothing')

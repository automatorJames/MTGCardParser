"""Runs a training script on another machine's GPU, through its MTG bot worker (the service arenas are played on).

    python -I -X utf8 remote.py setup WORKER VENV            the Python and packages of VENV as a bundle, once a worker
    python -I -X utf8 remote.py run WORKER OUTDIR SCRIPT [args...]   runs SCRIPT there, its output here, its files into OUTDIR
    python -I -X utf8 remote.py jobs WORKER
    python -I -X utf8 remote.py stop WORKER JOB WORD         ends a job of our own, if WORD is among its arguments

Arguments naming a local file or folder are sent along and replaced by their place there; `name=PATH` ones too. What the
script writes goes into the folder an argument `out:NAME` stands for, and comes back as it ends; the folder is the same
for the same OUTDIR, so a script that saves its state goes on when run again. Files and folders of 20 MB and more are sent
once and kept there until they change. A run stopped here goes on there to its end. Worker addresses and keys: %LOCALAPPDATA%/MTGBotWorker/keys.json and the arenas' own.
"""
import base64, hashlib, io, json, os, sys, time, urllib.error, urllib.request, zipfile

KEYS = os.path.expandvars('%LOCALAPPDATA%/MTGBotWorker/keys.json')
ENVS = os.path.expandvars('%LOCALAPPDATA%/MTGBotWorker/python-bundles.json')
RUNNER = r'''
import base64, os, runpy, sys, threading, time
root, out, script = os.path.dirname(os.path.abspath(__file__)), sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
sys.path.insert(0, os.path.dirname(script)); sys.argv = sys.argv[2:]
code = 0
try: runpy.run_path(script, run_name='__main__')
except SystemExit as e: code = e.code if isinstance(e.code, int) else (1 if e.code else 0)
except BaseException:
    import traceback; traceback.print_exc(file=sys.stdout); code = 1
sys.stdout.flush()
for folder, _, files in os.walk(out):
    for f in files:
        p = os.path.join(folder, f); d = base64.b64encode(open(p, 'rb').read()).decode()
        print('@@file', os.path.relpath(p, out).replace(os.sep, '/'), flush=True)
        for i in range(0, len(d), 60000): print('@@', d[i:i + 60000], sep='')
        print('@@end', flush=True)
sys.stdout.flush(); os._exit(code)
'''


def worker(name):
    keys = json.load(open(KEYS, encoding='utf-8-sig'))
    for k, v in keys.items():
        if k.lower() == name.lower() or name.lower() in k.lower():
            v = v if isinstance(v, dict) else {'key': v}
            low = {a.lower(): b for a, b in v.items()}
            url = low.get('url') or low.get('address') or (k if k.startswith('http') else f'http://{name.lower()}:8677')
            return url.rstrip('/'), low.get('key') or low.get('apikey')
    raise SystemExit(f'{name} is not in the keys file')


def call(at, method, path, body=None, kind='application/json', length=None):
    url, key = at
    q = urllib.request.Request(url + path, body, method=method, headers={'Authorization': f'Bearer {key}', 'Content-Type': kind})
    if length is not None: q.add_header('Content-Length', str(length))
    with urllib.request.urlopen(q, timeout=3600) as r:
        t = r.read(); return json.loads(t) if t else None


def has(at, h):
    try: call(at, 'GET', f'/api/bundles/{h}'); return True
    except urllib.error.HTTPError as e:
        if e.code == 404: return False
        raise


def send(at, h, path):
    size = os.path.getsize(path); t = time.time()
    with open(path, 'rb') as f: call(at, 'PUT', f'/api/bundles/{h}', f, 'application/zip', size)
    print(f'sent {size / 1e6:,.0f} MB in {time.time() - t:.0f} s', file=sys.stderr)


def setup(name, venv):
    """The base Python without its own packages, and the venv's packages, stored rather than squeezed (they barely shrink)."""
    at = worker(name)
    home = next(l.split('=', 1)[1].strip() for l in open(os.path.join(venv, 'pyvenv.cfg')) if l.startswith('home'))
    packages = os.path.join(venv, 'Lib', 'site-packages')
    names = sorted(x for x in os.listdir(packages) if x.endswith('.dist-info'))
    h = hashlib.sha256(('python1 ' + home + ' '.join(names)).encode()).hexdigest()[:32]
    if not has(at, h):
        temp = os.path.join(os.environ['TEMP'], f'pybundle-{h}.zip')
        skip = ('__pycache__', 'site-packages', 'test', 'Doc', 'tcl', 'include', 'libs', 'Scripts')
        with zipfile.ZipFile(temp, 'w', zipfile.ZIP_STORED, allowZip64=True) as z:
            for base, to, leave in ((home, 'python', skip), (packages, 'python/Lib/site-packages', ('__pycache__',))):
                for folder, dirs, files in os.walk(base):
                    dirs[:] = [d for d in dirs if d not in leave]
                    for f in files:
                        if f.endswith(('.lib', '.pdb', '.h', '.hpp')): continue
                        p = os.path.join(folder, f); z.write(p, to + '/' + os.path.relpath(p, base).replace(os.sep, '/'))
            z.writestr('runner.py', RUNNER)
        send(at, h, temp); os.remove(temp)
    envs = json.load(open(ENVS)) if os.path.exists(ENVS) else {}
    envs[name.lower()] = h; json.dump(envs, open(ENVS, 'w')); print('ready:', name, h)


def pack(sent, temp):
    with zipfile.ZipFile(temp, 'w', zipfile.ZIP_DEFLATED, compresslevel=1, allowZip64=True) as z:
        for path, to in sent:
            for p in files(path):
                z.write(p, to if p == path else to + '/' + os.path.relpath(p, path).replace(os.sep, '/'))


def files(path):
    return [path] if os.path.isfile(path) else [os.path.join(d, f) for d, _, fs in sorted(os.walk(path)) for f in sorted(fs)]


def large(at, path):
    """A large file or folder as a bundle of its own, named by its files' names, sizes and times."""
    h = hashlib.sha256(repr([(p, os.path.getsize(p), os.path.getmtime(p)) for p in files(path)]).encode()).hexdigest()[:32]
    if not has(at, h):
        temp = os.path.join(os.environ['TEMP'], f'data-{h}.zip'); pack([(path, os.path.basename(path))], temp); send(at, h, temp); os.remove(temp)
    return f'../{h}/{os.path.basename(path)}'


def run(name, outdir, script, args):
    at = worker(name); env = json.load(open(ENVS))[name.lower()]; os.makedirs(outdir, exist_ok=True)
    sent, made = {}, []

    def there(path):
        path = os.path.abspath(path)
        if sum(map(os.path.getsize, files(path))) >= 20e6: return large(at, path)
        if path not in sent: sent[path] = f'{len(sent)}/{os.path.basename(path)}'
        return '../@/' + sent[path]
    folder = os.path.dirname(os.path.abspath(script))
    for f in os.listdir(folder):
        if f.endswith('.py'): sent[os.path.join(folder, f)] = 'code/' + f
    for a in args:
        k, eq, v = a.partition('=')
        k, v = (k + eq, v) if eq and not os.path.exists(a) else ('', a)
        made.append((k, 'out', v[4:]) if v.startswith('out:') else (k, 'file', there(v)) if os.path.exists(v) else (k, 'text', v))
    temp = os.path.join(os.environ['TEMP'], f'job-{os.getpid()}.zip')
    pack(sorted(sent.items()), temp)
    h = hashlib.sha256(open(temp, 'rb').read()).hexdigest()[:32]
    if not has(at, h): send(at, h, temp)
    os.remove(temp)
    data = f'../{h}'; out = 'runs/' + hashlib.sha256(os.path.abspath(outdir).lower().encode()).hexdigest()[:12]
    argv = ['-W', 'ignore', '-I', '-X', 'utf8', '-u', 'runner.py', out, f'{data}/code/{os.path.basename(script)}']
    argv += [k + (f'{out}/{v}' if what == 'out' else v.replace('../@', data) if what == 'file' else v) for k, what, v in made]
    body = json.dumps({'bundle': env, 'exe': 'python/python.exe', 'args': argv, 'env': {'PYTHONIOENCODING': 'utf-8'}}).encode()
    while True:
        try: job = call(at, 'POST', '/api/jobs', body)['id']; break
        except urllib.error.HTTPError as e:
            if e.code != 409: raise SystemExit(e.read().decode())
            time.sleep(5)
    print(f'job {job} on {name}', file=sys.stderr); at_, name_, parts, rest = 0, None, [], ''

    def line(l):
        nonlocal name_, parts
        if l.startswith('@@file '): name_, parts = l[7:], []
        elif l == '@@end':
            p = os.path.abspath(os.path.join(outdir, name_)); assert p.startswith(os.path.abspath(outdir) + os.sep)
            os.makedirs(os.path.dirname(p), exist_ok=True); open(p, 'wb').write(base64.b64decode(''.join(parts))); print(f'came back: {p}', file=sys.stderr); name_ = None
        elif l.startswith('@@') and name_: parts.append(l[2:])
        else: print(l, flush=True)
    try:
        while True:
            s = call(at, 'GET', f'/api/jobs/{job}?from={at_}'); moved = s['next'] != at_; at_ = s['next']
            *whole, rest = (rest + s['output']).split('\n')
            for l in whole: line(l.rstrip('\r'))
            if s['state'] != 'running' and not moved:
                if s['state'] != 'done': print(s['state'], s['exitCode'], s['error'], file=sys.stderr)
                return s['exitCode'] or 0
            if not moved: time.sleep(2)
    except KeyboardInterrupt:  # (It goes on there; `stop` ends it.)
        print(f'job {job} goes on at {name}', file=sys.stderr); raise


def stop(name, job, word):
    """Ends one of our own jobs. `word` has to be among its arguments: a guard against ending the wrong one."""
    at = worker(name); it = next((x for x in call(at, 'GET', '/api/jobs') if x['id'] == job), None)
    if not it or it['state'] != 'running': raise SystemExit(f'{name} runs no job {job}')
    if word not in json.dumps(it): raise SystemExit(f'job {job} says nothing of {word}: left alone')
    call(at, 'DELETE', f'/api/jobs/{job}'); print(f'stopped {job} at {name}, begun {it["started"]}')


if __name__ == '__main__':
    what, *rest = sys.argv[1:] or ['']
    if what == 'setup': setup(*rest)
    elif what == 'run': sys.exit(run(rest[0], rest[1], rest[2], rest[3:]))
    elif what == 'stop': stop(*rest)
    elif what == 'jobs': print(json.dumps(call(worker(rest[0]), 'GET', '/api/jobs'), indent=1)[:3000])
    else: print(__doc__)

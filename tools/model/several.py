"""several.py [at=3] shared arguments … -- OUT.pt its own arguments … -- OUT.pt …: several trainings (policy.py) as one job, `at` a time, each line of
their output behind the training's name. An argument given twice (games=A games=B) is a list; one of a training's own goes before a shared one."""
import os
import subprocess
import sys
import threading


def main():
    groups = [[]]
    for a in sys.argv[1:]:
        if a == "--":
            groups.append([])
        else:
            groups[-1].append(a)
    shared, at = {}, 3
    for a in groups[0]:
        k, v = a.split("=", 1)
        if k == "at":
            at = int(v)
        else:
            shared[k] = shared[k] + "," + v if k in shared else v
    turn, code = threading.Semaphore(at), []

    def train(out, own):
        mine = {}
        for a in own:
            k, v = a.split("=", 1)
            mine[k] = mine[k] + "," + v if k in mine else v
        with turn:
            script = os.path.join(os.path.dirname(os.path.abspath(__file__)), "policy.py")
            p = subprocess.Popen([sys.executable, "-W", "ignore", "-I", "-X", "utf8", "-u", script, out] + [f"{k}={v}" for k, v in (shared | mine).items()],
                                 stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8", env=os.environ | {"OMP_NUM_THREADS": "2"})
            for line in p.stdout:
                print(f"{os.path.basename(out)[:-3]}| {line.rstrip()}", flush=True)
            code.append(p.wait())

    threads = [threading.Thread(target=train, args=(g[0], g[1:])) for g in groups[1:]]
    for t in threads:
        t.start()
    for t in threads:
        t.join()
    sys.exit(max(code))


if __name__ == "__main__":
    main()

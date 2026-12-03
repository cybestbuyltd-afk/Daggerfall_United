// NPC Voices - the Python voice server for Kokoro and Chatterbox, written next to its engine on every start.
// It speaks the same stdin/stdout protocol as Piper: one JSON request per line in, the WAV file name out.
using System.IO;

namespace NpcVoices
{
    public static class VoiceServerScript
    {
        public const string FileName = "npc_voice_server.py";

        /// <summary>Writes the script into folder (only when changed) and returns its path.</summary>
        public static string Write(string folder)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, FileName);
            string text = Source.Replace("\r\n", "\n");
            try
            {
                if (!File.Exists(path) || File.ReadAllText(path) != text)
                    File.WriteAllText(path, text);
            }
            catch (IOException) { }
            return path;
        }

        // Reason: the script uses single quotes only, so it can live in a C# verbatim string without escaping
        const string Source = @"# NPC Voices voice server (Kokoro / Chatterbox). Written by the NPC Voices mod; changes are overwritten.
import argparse, collections, json, os, sys, threading, time, traceback, wave

RESULTS = sys.stdout
sys.stdout = sys.stderr  # libraries print to stdout; only finished file names may go to the game


# region agent log
import time


def dbg(**fields):
    try:
        sys.stderr.write('DBG ' + json.dumps(fields) + '\n')
        sys.stderr.flush()
    except Exception:
        pass
# endregion


def stable_hash(text):
    # Same FNV-1a hash as VoiceCatalog.StableHash, so a person keeps one voice across sessions
    h = 2166136261
    for ch in text:
        h ^= ord(ch)
        h = (h * 16777619) & 0xffffffff
    return h & 0x7fffffff


def is_female(gender):
    return gender.strip().lower().startswith('f')


def is_male(gender):
    return gender.strip().lower().startswith('m')


def pick(pool_f, pool_m, gender):
    if is_female(gender) and pool_f:
        return pool_f
    if is_male(gender) and pool_m:
        return pool_m
    return pool_f + pool_m


def write_wav(path, samples, rate):
    import numpy as np
    data = np.clip(np.asarray(samples, dtype=np.float32).reshape(-1), -1.0, 1.0)
    pcm = (data * 32767.0).astype('<i2')
    tmp = path + '.part'
    with wave.open(tmp, 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(int(rate))
        w.writeframes(pcm.tobytes())
    os.replace(tmp, path)


KOKORO_FEMALE = ['af_heart', 'af_bella', 'af_nicole', 'bf_emma', 'af_aoede', 'af_kore', 'af_sarah', 'bf_isabella']
KOKORO_MALE = ['am_michael', 'am_fenrir', 'am_puck', 'bm_george', 'bm_fable']


class KokoroVoices:
    def __init__(self, folder):
        import onnxruntime as rt
        from kokoro_onnx import Kokoro
        # 4 threads speak as fast as all 16 (measured: 3.9 s for 10.5 s of speech) with half the CPU, so the game keeps its cores
        options = rt.SessionOptions()
        options.intra_op_num_threads = 4
        options.inter_op_num_threads = 1
        session = rt.InferenceSession(os.path.join(folder, 'kokoro-v1.0.onnx'), sess_options=options,
                                      providers=['CPUExecutionProvider'])
        self.k = Kokoro.from_session(session, os.path.join(folder, 'voices-v1.0.bin'))
        have = set(self.k.get_voices())
        # Only voices graded C or better in Kokoro's VOICES.md; the D and F voices (am_adam, af_jessica, bm_daniel...)
        # sound robotic and spoil every blend they are part of
        self.female = [n for n in KOKORO_FEMALE if n in have]
        self.male = [n for n in KOKORO_MALE if n in have]
        self.styles = {}

    def style(self, key, gender, req):
        # A blend kept for this person (first|second|weight). Otherwise the same hash as before.
        spec = (req or {}).get('kokoro') or ''
        parts = spec.split('|') if spec else []
        names = self.female + self.male
        locked = len(parts) == 3 and parts[0] in names and parts[1] in names
        token = spec if locked else (key or 'someone')
        cached = self.styles.get(token)
        if cached is not None:
            return cached
        if locked:
            first, second = parts[0], parts[1]
            try:
                weight = int(parts[2]) / 100.0
            except Exception:
                weight = 0.8
            weight = min(0.9, max(0.7, weight))
        else:
            pool = pick(self.female, self.male, gender)
            h = stable_hash(key or 'someone')
            first = pool[h % len(pool)]
            # The second voice has the same accent (a US-UK mix sounds artificial) and is the smaller part
            same = [n for n in pool if n[0] == first[0] and n != first] or [first]
            second = same[(h // 7) % len(same)]
            weight = 0.7 + ((h // 49) % 21) / 100.0
        mixed = self.k.get_voice_style(first) * weight + self.k.get_voice_style(second) * (1.0 - weight)
        lang = 'en-gb' if first[0] == 'b' else 'en-us'
        self.styles[token] = (mixed, lang)
        return self.styles[token]

    def speak(self, req, path):
        style, lang = self.style(req.get('key', ''), req.get('gender', ''), req)
        speed = min(2.0, max(0.5, float(req.get('speed', 1.0))))
        samples, rate = self.k.create(req['text'], voice=style, speed=speed, lang=lang)
        write_wav(path, samples, rate)


class ChatterboxVoices:
    def __init__(self, folder):
        import torch
        from chatterbox.tts import ChatterboxTTS
        device = 'cuda' if torch.cuda.is_available() else 'cpu'
        print('chatterbox device: ' + device)
        self.m = ChatterboxTTS.from_pretrained(device=device)
        refs = os.path.join(folder, 'voices')
        files = sorted(f for f in os.listdir(refs) if f.lower().endswith('.wav')) if os.path.isdir(refs) else []
        self.female = [os.path.join(refs, f) for f in files if f.lower().startswith('f')]
        self.male = [os.path.join(refs, f) for f in files if f.lower().startswith('m')]
        self.default = self.m.conds
        self.conds = {}
        # Reason: the first voice prepared costs about 16 s (one-time warm-up), later ones about 0.25 s;
        # preparing all clips while loading keeps that wait out of the first conversation
        for clip in self.female + self.male:
            try:
                self.m.prepare_conditionals(clip, exaggeration=0.5)
                self.conds[clip] = self.m.conds
            except Exception:
                traceback.print_exc()

    def speak(self, req, path):
        ex = min(1.5, max(0.25, float(req.get('exaggeration', 0.5))))
        pool = pick(self.female, self.male, req.get('gender', ''))
        prep = 0.0
        wanted = os.path.basename(req.get('clip') or '')
        clip = ''
        if wanted and pool:
            for one in pool:
                if os.path.basename(one).lower() == wanted.lower():
                    clip = one
                    break
        if pool and not clip:
            clip = pool[stable_hash(req.get('key', '') or 'someone') % len(pool)]
        if clip:
            if clip not in self.conds:
                t0 = time.time()
                self.m.prepare_conditionals(clip, exaggeration=ex)
                prep = time.time() - t0
                self.conds[clip] = self.m.conds
            self.m.conds = self.conds[clip]
        elif self.default is not None:
            self.m.conds = self.default
        t1 = time.time()
        wav = self.m.generate(req['text'], exaggeration=ex, cfg_weight=0.5)
        samples = wav.squeeze(0).detach().cpu().numpy()
        # region agent log
        dbg(hyp='DE', event='generated', file=req.get('output_file'), chars=len(req['text']), gen_s=round(time.time() - t1, 2),
            audio_s=round(len(samples) / float(self.m.sr), 2), prepare_s=round(prep, 2), exaggeration=ex)
        # endregion
        write_wav(path, samples, self.m.sr)


def main():
    p = argparse.ArgumentParser()
    p.add_argument('--engine', required=True, choices=['kokoro', 'chatterbox'])
    p.add_argument('--dir', required=True)
    p.add_argument('--cache', default='.')
    p.add_argument('--prefetch', action='store_true')
    args = p.parse_args()
    t_load = time.time()
    voices = KokoroVoices(args.dir) if args.engine == 'kokoro' else ChatterboxVoices(args.dir)
    print('voice server ready: ' + args.engine)
    # region agent log
    dbg(hyp='A', event='model loaded', engine=args.engine, load_s=round(time.time() - t_load, 1))
    # endregion
    if args.prefetch:
        return
    # stdin is read on its own thread so a cancel (the player interrupted) can drop lines that wait behind the one
    # being voiced; None marks the end of input (the game closed it)
    pending = collections.deque()
    ready = threading.Condition()

    def reader():
        for raw in sys.stdin:
            raw = raw.strip()
            if not raw:
                continue
            try:
                req = json.loads(raw)
            except ValueError:
                traceback.print_exc()
                continue
            with ready:
                if req.get('cancel'):
                    # region agent log
                    dbg(hyp='B', event='cancel', dropped=[r.get('output_file') for r in pending if r])
                    # endregion
                    pending.clear()
                else:
                    req['_received'] = time.time()
                    pending.append(req)
                    # region agent log
                    dbg(hyp='A', event='received', file=req.get('output_file'), queue=len(pending))
                    # endregion
                ready.notify()
        with ready:
            pending.append(None)
            ready.notify()

    threading.Thread(target=reader, daemon=True).start()
    while True:
        with ready:
            while not pending:
                ready.wait()
            req = pending.popleft()
        if req is None:
            return
        try:
            # region agent log
            dbg(hyp='A', event='start', file=req.get('output_file'), waited_s=round(time.time() - req.get('_received', time.time()), 2))
            # endregion
            path = os.path.join(args.cache, os.path.basename(req['output_file']))
            voices.speak(req, path)
            RESULTS.write(path + '\n')
            RESULTS.flush()
        except Exception as e:
            # region agent log
            dbg(hyp='C', event='error', file=req.get('output_file'), error=repr(e)[:300])
            # endregion
            traceback.print_exc()


if __name__ == '__main__':
    code = 0
    try:
        main()
    except BaseException:
        traceback.print_exc()
        code = 1
    finally:
        sys.stderr.flush()
        # The game closed stdin (or quit): leave at once so the graphics card memory is freed
        os._exit(code)
";
    }
}

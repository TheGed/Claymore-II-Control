"""v1.11 language helper (D8). English text is the key of every translation.

  python tools/i18n.py scan  [out.txt]   list string literals in the app's .cs files with a guess (UI / skip / ?)
  python tools/i18n.py wrap  plan.txt    wrap the literals marked UI in a plan file with L.T("…") / L.F($"…")
  python tools/i18n.py keys  [out.json]  every key: XAML texts + L.T / L.F literals in code (app/…/Lang/keys.json)
  python tools/i18n.py check             per language: missing keys, unused keys, broken {0} placeholders

Files are read as utf-8-sig and written back with the BOM they had.
"""
import io, json, os, re, sys
import xml.etree.ElementTree as ET

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
APP = os.path.join(ROOT, 'app', 'ClaymoreIIControl')
LANG = os.path.join(APP, 'Lang')


def cs_files():
    for d, _, fs in os.walk(APP):
        if os.sep + 'obj' in d or os.sep + 'bin' in d:
            continue
        for f in fs:
            if f.endswith('.cs') and not f.endswith('.g.cs') and not f.endswith('.local.cs'):
                yield os.path.join(d, f)


def read(path):
    with open(path, 'rb') as fh:
        raw = fh.read()
    bom = raw.startswith(b'\xef\xbb\xbf')
    return raw.decode('utf-8-sig'), bom


def write(path, text, bom):
    with open(path, 'wb') as fh:
        if bom:
            fh.write(b'\xef\xbb\xbf')
        fh.write(text.encode('utf-8'))


# ---------------------------------------------------------------- C# literal tokenizer
ESC = {'n': '\n', 't': '\t', 'r': '\r', '0': '\0', '\\': '\\', '"': '"', "'": "'", 'a': '\a', 'b': '\b', 'f': '\f', 'v': '\v', 'e': '\x1b'}


class Lit:
    def __init__(self, start, end, kind, value, holes=None, depth=0):
        self.start, self.end, self.kind, self.value, self.holes, self.depth = start, end, kind, value, holes or [], depth


def parse(src):
    """All string literals (also those inside interpolation holes) as Lit objects.
    value = the string the compiler makes; for $"…" it is the composite format (FormattableString.Format)."""
    out = []
    i, n = 0, len(src)

    def skip_expr(i, depth, closers):
        # inside an interpolation hole: read until the matching } (or a top-level , / : for alignment / format)
        par = 0
        while i < n:
            c = src[i]
            if c in '([{':
                par += 1; i += 1; continue
            if c in ')]':
                par -= 1; i += 1; continue
            if c == '}':
                if par == 0:
                    return i
                par -= 1; i += 1; continue
            if par == 0 and c in closers:
                return i
            j = lit_at(i, depth)
            if j is not None:
                i = j; continue
            if c == "'":
                i = char_lit(i); continue
            i += 1
        return i

    def char_lit(i):
        i += 1
        while i < n and src[i] != "'":
            i += 2 if src[i] == '\\' else 1
        return i + 1

    def lit_at(i, depth):
        # returns end index if a string literal starts at i (and records it), else None
        m = re.match(r'(\$+@?|@\$+|@)?("""+|")', src[i:i + 10])
        if not m:
            return None
        pre, q = m.group(1) or '', m.group(2)
        if i > 0 and (src[i - 1].isalnum() or src[i - 1] == '_') and pre == '':
            return None
        interp = '$' in pre
        verb = '@' in pre
        raw = len(q) >= 3
        j = i + len(pre) + len(q)
        val, holes, k = [], [], 0
        while j < n:
            c = src[j]
            if raw and src.startswith(q, j):
                j += len(q); break
            if not raw and c == '"':
                if verb and j + 1 < n and src[j + 1] == '"':
                    val.append('"'); j += 2; continue
                j += 1; break
            if not raw and not verb and c == '\\':
                e = src[j + 1]
                if e == 'u':
                    val.append(chr(int(src[j + 2:j + 6], 16))); j += 6; continue
                if e == 'x':
                    m2 = re.match(r'[0-9a-fA-F]{1,4}', src[j + 2:]); val.append(chr(int(m2.group(0), 16))); j += 2 + len(m2.group(0)); continue
                val.append(ESC.get(e, e)); j += 2; continue
            if interp and c == '{':
                if src[j + 1] == '{' and not raw:
                    val.append('{{'); j += 2; continue
                # a hole
                e0 = j + 1
                e1 = skip_expr(e0, depth + 1, ',:')
                spec = ''
                while e1 < n and src[e1] in ',:':
                    if src[e1] == ',':
                        e2 = skip_expr(e1 + 1, depth + 1, ':')
                        spec += src[e1:e2]; e1 = e2
                    else:
                        e2 = src.index('}', e1)
                        spec += src[e1:e2]; e1 = e2
                holes.append(src[e0:e1 if not spec else e1 - len(spec)].strip())
                val.append('{' + str(k) + spec + '}'); k += 1
                j = e1 + 1
                continue
            if interp and c == '}' and not raw and j + 1 < n and src[j + 1] == '}':
                val.append('}}'); j += 2; continue
            val.append(c); j += 1
        out.append(Lit(i, j, ('interp' if interp else 'plain') + ('-verb' if verb else '') + ('-raw' if raw else ''), ''.join(val), holes, depth))
        return j

    while i < n:
        c = src[i]
        if src.startswith('//', i):
            i = src.find('\n', i); i = n if i < 0 else i; continue
        if src.startswith('/*', i):
            i = src.find('*/', i) + 2; continue
        if c == "'":
            i = char_lit(i); continue
        j = lit_at(i, 0)
        if j is not None:
            i = j; continue
        i += 1
    return out


# ---------------------------------------------------------------- guessing which literals are UI text
SKIP_BEFORE = re.compile(r'(\b(Get[BDIS]?|Set[BDI]?|GetBool|GetInt|GetDouble|Read|Write|Remove|SetResourceReference|FindResource|TryFindResource|'
                         r'Combine|GetFolderPath|GetEnvironmentVariable|Start|Send|SendAsync|Query|Regex|IsMatch|Match|Replace|Split|Trim|'
                         r'StartsWith|EndsWith|Contains|IndexOf|Equals|Compare|Parse|TryParse|ParseExact|TryParseExact|ToString|Log|Error|Info|Warn|'
                         r'Mutex|EventWaitHandle|OpenExisting|GetProperty|GetValue|SetValue|CreateSubKey|OpenSubKey|DeleteValue|Exists|GetFiles|'
                         r'nameof|Section|Key|Has|Del|Delete|Ini|Load|Save|Command|Arg|Dll(Import)?|EntryPoint|Assembly|Uri|Pack|Uri)\s*\(\s*(\w+\s*,\s*)*$'
                         r'|\bTag\s*[:=]\s*$|\bcase\s+$|[!=]=\s*$|\bis\s+$|\[\s*$|=>\s*$(?#lambda bodies are reviewed by hand)|AppLog\.\w+\(\s*$'
                         r'|\bName\s*=\s*$|\bFontFamily\s*\(\s*$|\bKey\s*=\s*$|\bId\s*=\s*$|\bFile\w*\s*=\s*$|\bPath\w*\s*=\s*$|\bArguments\s*=\s*$|\bFileName\s*=\s*$)')
UI_BEFORE = re.compile(r'(\b(Text|Content|Header|ToolTip|Title|Description|Label|Message|Caption|Hint|Note|Sub|Body|Foot|Link|TitleRow|'
                       r'MakeCardWindow|Show|Ask|Confirm|Info|Warn|Toast|Status|SetStatus|Notice|Flash|Tip)\s*[:=(]\s*$)|\?\s*$|:\s*$|\+\s*$')


def looks_text(v):
    s = re.sub(r'\{\d+[^}]*\}', '', v)
    if not re.search(r'[A-Za-z]{2}', s):
        return False
    if re.fullmatch(r'[A-Z0-9_ |:=.\-]+', s.strip()):
        return False  # bridge commands like STATUS, APP EXIT
    if re.search(r'[\\/]|\.(ini|json|exe|txt|csv|log|lnk|zip|png|wav|rog|cs|dll)\b|^https?:|^[a-z]+:[a-z]|^#[0-9A-Fa-f]', s):
        return False
    if re.fullmatch(r'[yMdHhmsft:\-/ .,]+', s.strip()) or re.fullmatch(r'[A-Za-z]+[0-9.][A-Za-z0-9.]*', s.strip()):
        return False  # date formats, ids like E131Devices / Schedule.Service
    if re.fullmatch(r'[a-z0-9_\-.:]+', s):
        return False  # ids, keys, tags
    return True


def guess(src, lit):
    if lit.depth > 0 and lit.kind.startswith('interp'):
        return '?'
    v = lit.value
    if not looks_text(v):
        return 'skip'
    line_start = src.rfind('\n', 0, lit.start) + 1
    before = src[line_start:lit.start]
    if re.search(r'\bL\.[TF]\(\s*$', before):
        return 'done'
    if SKIP_BEFORE.search(before):
        return '?'
    words = len(re.findall(r'[A-Za-z]+', re.sub(r'\{\d+[^}]*\}', '', v)))
    if words >= 2 or v.endswith(('…', '.', '?', '!', ':')):
        return 'UI'
    return '?'


def cmd_scan(out):
    lines = []
    for p in sorted(cs_files()):
        src, _ = read(p)
        rel = os.path.relpath(p, APP)
        for lit in parse(src):
            g = guess(src, lit)
            if g in ('skip', 'done'):
                continue
            ln = src.count('\n', 0, lit.start) + 1
            lines.append(f'{g}\t{rel}\t{ln}\t{lit.start}\t{json.dumps(lit.value, ensure_ascii=False)}\t{src[src.rfind(chr(10), 0, lit.start) + 1:lit.start].strip()[-60:]}')
    with io.open(out, 'w', encoding='utf-8') as fh:
        fh.write('\n'.join(lines) + '\n')
    print(len(lines), 'literals ->', out)


def cmd_wrap(plan):
    """plan lines: '<UI|x|?>\tfile\tline\toffset\t"value"\t…' — only UI lines are wrapped (offsets from the scan)."""
    todo = {}
    for line in io.open(plan, encoding='utf-8'):
        parts = line.rstrip('\n').split('\t')
        if len(parts) < 5 or parts[0] != 'UI':
            continue
        todo.setdefault(parts[1], set()).add(int(parts[3]))
    for rel, offs in todo.items():
        p = os.path.join(APP, rel)
        src, bom = read(p)
        lits = [l for l in parse(src) if l.start in offs]
        if len(lits) != len(offs):
            print('WARN', rel, 'offsets moved; rescan'); continue
        ins = []   # (position, order, text): applied from the end so nested literals (inside $"{…}") stay right
        for l in lits:
            ins.append((l.start, 1, 'L.F(' if l.kind.startswith('interp') else 'L.T('))
            ins.append((l.end, 0, ')'))
        for pos, _, t in sorted(ins, reverse=True):
            src = src[:pos] + t + src[pos:]
        if 'using ClaymoreIIControl.Services;' not in src and 'namespace ClaymoreIIControl.Services' not in src:
            src = re.sub(r'^(using [^\n]+;\n)(?!using)', r'\1using ClaymoreIIControl.Services;\n', src, count=1, flags=re.M)
        write(p, src, bom)
        print('wrapped', len(lits), rel)


# ---------------------------------------------------------------- keys
XAML_ATTRS = ('Text', 'Content', 'Header', 'ToolTip', 'Title', 'AutomationProperties.Name', 'PlaceholderText')


def xaml_keys():
    keys = {}
    for d, _, fs in os.walk(APP):
        if os.sep + 'obj' in d or os.sep + 'bin' in d:
            continue
        for f in fs:
            if not f.endswith('.xaml'):
                continue
            p = os.path.join(d, f)
            src, _ = read(p)
            tree = ET.fromstring(src.encode('utf-8'))
            for el in tree.iter():
                for a, v in el.attrib.items():
                    name = a.split('}')[-1]
                    if name in XAML_ATTRS and v and not v.startswith('{') and re.search(r'[A-Za-z]', v):
                        keys.setdefault(v, os.path.relpath(p, APP))
                tag = el.tag.split('}')[-1]
                if el.text and el.text.strip() and tag in ('ComboBoxItem', 'Run', 'TextBlock', 'Hyperlink', 'ListBoxItem', 'Button', 'CheckBox', 'RadioButton', 'Label', 'TabItem', 'Span', 'Bold', 'Italic'):
                    t = re.sub(r'\s+', ' ', el.text.strip())
                    if re.search(r'[A-Za-z]', t):
                        keys.setdefault(t, os.path.relpath(p, APP))
                if el.tail and el.tail.strip() and re.search(r'[A-Za-z]', el.tail):
                    keys.setdefault(re.sub(r'\s+', ' ', el.tail.strip()), os.path.relpath(p, APP))
    return keys


def code_keys():
    keys = {}
    for p in cs_files():
        src, _ = read(p)
        for lit in parse(src):
            before = src[max(0, lit.start - 6):lit.start]
            if re.search(r'\bL\.[TF]\($', before):
                keys.setdefault(lit.value, os.path.relpath(p, APP))
    return keys


def name_keys():
    # names the app translates when it shows them (L.T(name)): themes, palettes / colour sets, link rating, built-in key groups (v1.12)
    keys = {k: 'names' for k in ('Good', 'Fair', 'Weak')}
    for f, pat in (('Services/ThemeManager.cs', r'new\("([^"]+)",\s*(?:true|false)'), ('Services/ColourLibrary.cs', r'(?:P|new)\(\s*"([^"]+)"'),
                   ('Services/KeyGroups.cs', r'\("([^"]+)", (?:new\[|"QW|Numpad\))')):
        src, _ = read(os.path.join(APP, f))
        for m in re.finditer(pat, src):
            keys.setdefault(m.group(1), os.path.basename(f))
    return keys


def all_keys():
    k = xaml_keys()
    for a, b in name_keys().items():
        k.setdefault(a, b)
    for a, b in code_keys().items():
        k.setdefault(a, b)
    return k


def cmd_keys(out=None):
    k = all_keys()
    out = out or os.path.join(LANG, 'keys.json')
    os.makedirs(os.path.dirname(out), exist_ok=True)
    with io.open(out, 'w', encoding='utf-8') as fh:
        json.dump({key: src for key, src in sorted(k.items(), key=lambda kv: (kv[1], kv[0]))}, fh, ensure_ascii=False, indent=1)
    print(len(k), 'keys ->', out)
    # v1.25 (owner): a blank file for a new language - copy it to <code>.json and fill in the right-hand side
    # (see Lang/glossary.md for the terms); kept in step with the app's texts every time the keys are listed
    if out == os.path.join(LANG, 'keys.json'):
        tpl = os.path.join(LANG, '_new-language.json')
        with io.open(tpl, 'w', encoding='utf-8') as fh:
            json.dump({key: '' for key in sorted(k)}, fh, ensure_ascii=False, indent=1)
        print(len(k), 'blank entries ->', tpl)


def holes(s):
    return sorted(re.findall(r'(?<!\{)\{\d+(?:[,:][^}]*)?\}', s))


def cmd_check():
    keys = all_keys()
    bad = 0
    for f in sorted(os.listdir(LANG)):
        if not f.endswith('.json') or f == 'keys.json' or f.startswith('_'):
            continue
        tr = json.load(io.open(os.path.join(LANG, f), encoding='utf-8-sig'))
        missing = [k for k in keys if not (tr.get(k) or '').strip()]
        unused = [k for k in tr if k not in keys]
        broken = [k for k, v in tr.items() if k in keys and holes(k) != holes(v)]
        print(f'{f}: {len(tr)} entries, missing {len(missing)}, unused {len(unused)}, placeholder errors {len(broken)}')
        for k in broken[:20]:
            print('   placeholders:', json.dumps(k, ensure_ascii=False)[:120])
        for k in missing[:20]:
            print('   missing:', json.dumps(k, ensure_ascii=False)[:120])
        bad += len(broken) + len(missing)
    return bad


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    c = sys.argv[1] if len(sys.argv) > 1 else ''
    if c == 'scan':
        cmd_scan(sys.argv[2] if len(sys.argv) > 2 else 'i18n-scan.txt')
    elif c == 'wrap':
        cmd_wrap(sys.argv[2])
    elif c == 'keys':
        cmd_keys(sys.argv[2] if len(sys.argv) > 2 else None)
    elif c == 'check':
        sys.exit(1 if cmd_check() else 0)
    else:
        print(__doc__)

# Checa se o código compila usando o csc do próprio Unity e os .rsp do Bee (sem abrir o Unity).
# Uso: python -I compilar_sem_hub.py C:\RAFT-MOBILE\Jogo
import glob, os, re, subprocess, sys

JOGO = sys.argv[1]
EDITOR = r'C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Data'
DOTNET = os.path.join(EDITOR, 'NetCoreRuntime', 'dotnet.exe')
CSC = os.path.join(EDITOR, 'DotNetSdkRoslyn', 'csc.dll')
SAIDA = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'externas', 'checagem')
os.makedirs(SAIDA, exist_ok=True)
os.chdir(JOGO)
DAG = max(glob.glob('Library/Bee/artifacts/*/Jogo.Editor.rsp'), key=os.path.getmtime).replace('\\', '/').rsplit('/', 1)[0]
RAIZ = 'Assets/_Projeto'

def assembly(cs):
    pasta = os.path.dirname(cs)
    while pasta.startswith(RAIZ):
        for f in os.listdir(pasta):
            if f.endswith('.asmdef'):
                return os.path.splitext(f)[0]
            if f.endswith('.asmref'):
                return os.path.splitext(f)[0]
        pasta = os.path.dirname(pasta)
    return None

por = {}
for cs in glob.glob(RAIZ + '/**/*.cs', recursive=True):
    cs = cs.replace('\\', '/')
    por.setdefault(assembly(cs), []).append(cs)

falhou = 0
for nome in ('Jogo.Core', 'Jogo', 'Jogo.Editor', 'Jogo.Testes'):
    linhas = open(f'{DAG}/{nome}.rsp', encoding='utf-8-sig').read().splitlines()
    novo = []
    for l in linhas:
        if re.match(r'^"?[^-/].*\.cs"?$', l.strip()) and RAIZ in l:
            continue  # a lista de fontes é refeita abaixo (pega arquivos novos)
        if l.startswith(('-out:', '-refout:', '-analyzer', '-additionalfile', '/additionalfile', '-generatedfilesout')):
            continue
        for dep in ('Jogo.Core', 'Jogo', 'Jogo.Editor'):
            l = re.sub(r'(-r:")[^"]*/' + re.escape(dep) + r'(\.ref)?\.dll"',
                       lambda m: m.group(1) + SAIDA.replace('\\', '/') + '/' + dep + '.dll"', l)
        novo.append(l)
    novo.append(f'-out:"{SAIDA}/{nome}.dll"')
    novo += [f'"{c}"' for c in sorted(por.get(nome, []))]
    rsp = os.path.join(SAIDA, nome + '.rsp')
    open(rsp, 'w', encoding='utf-8').write('\n'.join(novo))
    r = subprocess.run([DOTNET, CSC, '-noconfig', '-nologo', '@' + rsp], capture_output=True, text=True, encoding='utf-8', errors='replace')
    erros = sorted({l for l in (r.stdout + r.stderr).splitlines() if ': error ' in l or l.startswith('error ')})
    print(f'{nome}: {len(por.get(nome, []))} arquivos, {len(erros)} erro(s)')
    for e in erros[:12]:
        print('   ', e[:260])
    falhou |= bool(erros) or r.returncode != 0
    if r.returncode != 0 and not erros:
        print('   saída:', (r.stdout + r.stderr)[:500])
    if erros:
        break
sys.exit(1 if falhou else 0)

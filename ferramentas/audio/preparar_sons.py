# preparar_sons.py — M2-04: prepara os efeitos sonoros do jogo em Jogo/Assets/_Projeto/Audio/Sons/<id>_<n>.ogg.
#
# Como usar (na pasta C:\RAFT-MOBILE, com o ffmpeg no PATH):
#   python -I ferramentas\audio\preparar_sons.py
#
# - Sons da Kenney (CC0; pacotes em Arte/Fontes/Pacotes/kenney_*-sounds|rpg-audio, fora do git): viram mono 32 kHz,
#   sem silêncio no começo, pico normalizado em -1 dB (o volume final fica no EventoAudio).
# - Sons que os pacotes não têm (água, pavio, motor de avião ao longe, sinalizador, braseiro, bolhas) são
#   sintetizados aqui (numpy), feitos para este projeto: mesma licença do jogo.
# O MontarAudio.cs (Unity) liga cada <id>_*.ogg ao Resources/Audio/<id>.asset.
import os
import subprocess
import sys
import tempfile
import wave

import numpy as np

RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
PACOTES = os.path.join(RAIZ, 'Arte', 'Fontes', 'Pacotes')
SAIDA = os.path.join(RAIZ, 'Jogo', 'Assets', '_Projeto', 'Audio', 'Sons')
TAXA = 32000

IMP = 'kenney_impact-sounds/Audio/'
INT = 'kenney_interface-sounds/Audio/'
RPG = 'kenney_rpg-audio/Audio/'
SF = 'kenney_sci-fi-sounds/Audio/'

# id -> lista de fontes: 'pacote/arquivo' (com filtro ffmpeg opcional após '|') ou 'sintese:<nome>'
SONS = {
    'golpe_acerto': [IMP + 'impactPunch_medium_000.ogg', IMP + 'impactPunch_medium_001.ogg', IMP + 'impactPunch_medium_002.ogg'],
    'golpe_erro': [RPG + 'knifeSlice.ogg', RPG + 'knifeSlice2.ogg'],
    'flecha_tiro': [INT + 'pluck_001.ogg', INT + 'pluck_002.ogg'],
    'flecha_acerto': [IMP + 'impactSoft_medium_000.ogg', IMP + 'impactSoft_medium_001.ogg', IMP + 'impactSoft_medium_002.ogg'],
    'canhao_tiro': [SF + 'lowFrequency_explosion_000.ogg', SF + 'lowFrequency_explosion_001.ogg'],
    'canhao_impacto': [SF + 'explosionCrunch_002.ogg', SF + 'explosionCrunch_003.ogg'],
    'canhao_pavio': ['sintese:pavio'],
    'madeira_quebra': [IMP + 'impactWood_heavy_000.ogg', IMP + 'impactWood_heavy_001.ogg', IMP + 'impactWood_heavy_002.ogg'],
    'bau_abre': [RPG + 'doorOpen_1.ogg'],
    'navio_afunda': [RPG + 'creak2.ogg|asetrate=48000*0.6,aresample=48000', RPG + 'creak1.ogg|asetrate=48000*0.55,aresample=48000'],
    'navio_rendido': [IMP + 'impactMetal_heavy_001.ogg', IMP + 'impactMetal_heavy_003.ogg'],
    'navio_sino': [IMP + 'impactBell_heavy_000.ogg', IMP + 'impactBell_heavy_001.ogg'],
    'nivel_subiu': [INT + 'confirmation_002.ogg'],
    'desbloqueio': [INT + 'confirmation_001.ogg'],
    'puzzle_resolvido': [INT + 'confirmation_004.ogg'],
    'puzzle_erro': [INT + 'error_006.ogg'],
    'colecionavel': [INT + 'glass_004.ogg'],
    'pirata_tiro': [SF + 'explosionCrunch_000.ogg', SF + 'explosionCrunch_001.ogg'],
    'pirata_morre': [IMP + 'impactSoft_heavy_000.ogg', IMP + 'impactSoft_heavy_001.ogg'],
    'aviao_motor_longe': ['sintese:motor'],
    'aviao_drop': [RPG + 'cloth1.ogg', RPG + 'clothBelt.ogg'],
    'drop_agua': ['sintese:respingo1', 'sintese:respingo2'],
    'sinalizador_tiro': ['sintese:sinalizador'],
    'sinalizador_estouro': [SF + 'explosionCrunch_004.ogg'],
    'coleta': [RPG + 'handleSmallLeather.ogg', RPG + 'handleSmallLeather2.ogg'],
    'placa': [IMP + 'impactPlate_medium_000.ogg', IMP + 'impactPlate_medium_001.ogg'],
    'alavanca': [RPG + 'metalLatch.ogg', RPG + 'metalClick.ogg'],
    'braseiro_acende': ['sintese:braseiro'],
    'porta_abre': [RPG + 'doorOpen_2.ogg|asetrate=48000*0.8,aresample=48000'],
    'tubarao_morde': [IMP + 'impactPunch_heavy_000.ogg', IMP + 'impactPunch_heavy_001.ogg', IMP + 'impactPunch_heavy_002.ogg'],
    'sem_ar': ['sintese:bolhas'],
}


# ---------- síntese (numpy, determinística) ----------
def passa_baixa(x, corte):
    """Filtro de um polo; corte pode variar no tempo (array)."""
    corte = np.broadcast_to(np.asarray(corte, dtype=np.float64), x.shape)
    a = 1.0 - np.exp(-2.0 * np.pi * corte / TAXA)
    y = np.empty_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc += a[i] * (x[i] - acc)
        y[i] = acc
    return y


def passa_alta(x, corte):
    return x - passa_baixa(x, corte)


def envelope(n, ataque, queda):
    t = np.arange(n) / TAXA
    env = np.minimum(1.0, t / max(ataque, 1e-4))
    return env * np.exp(-t / queda)


def bolha(rng, n, inicio, f0, dur):
    y = np.zeros(n)
    k = int(dur * TAXA)
    i0 = int(inicio * TAXA)
    if i0 + k > n:
        k = n - i0
    if k <= 0:
        return y
    t = np.arange(k) / TAXA
    f = f0 * (1.0 + 1.8 * t / dur)  # a bolha sobe de tom
    fase = 2 * np.pi * np.cumsum(f) / TAXA
    y[i0:i0 + k] = np.sin(fase) * np.exp(-t / (dur * 0.35)) * np.minimum(1.0, t / 0.002)
    return y


def sintese(nome):
    rng = np.random.default_rng(sum(map(ord, nome)))  # semente fixa: o mesmo som a cada geração
    if nome == 'pavio':  # chiado de pavio com estalos, 1,6 s
        n = int(1.6 * TAXA)
        ruido = rng.standard_normal(n)
        chiado = passa_alta(ruido, 3500.0) * (0.55 + 0.45 * passa_baixa(rng.standard_normal(n), 12.0) * 4)
        estalos = np.zeros(n)
        for i in rng.integers(0, n - 200, 38):
            estalos[i:i + 60] += rng.uniform(0.4, 1.0) * np.exp(-np.arange(60) / 9.0) * rng.choice([-1, 1])
        t = np.arange(n) / TAXA
        env = np.minimum(1.0, t / 0.04) * np.minimum(1.0, (1.6 - t) / 0.25)
        return (0.6 * chiado + 0.8 * passa_alta(estalos, 1500.0)) * env
    if nome.startswith('respingo'):  # objeto caindo na água, 1,3 s
        n = int(1.3 * TAXA)
        t = np.arange(n) / TAXA
        corte = 600.0 + 5200.0 * np.exp(-t / 0.12)
        corpo = passa_baixa(rng.standard_normal(n), corte) * envelope(n, 0.004, 0.22) * 2.2
        baque = np.sin(2 * np.pi * (70 + 40 * np.exp(-t / 0.05)) * t) * envelope(n, 0.002, 0.07) * 0.6
        bolhas = sum(bolha(rng, n, rng.uniform(0.08, 0.8), rng.uniform(380, 1100), rng.uniform(0.04, 0.09)) * rng.uniform(0.15, 0.4)
                     for _ in range(9 if nome.endswith('1') else 13))
        return corpo + baque + bolhas
    if nome == 'motor':  # avião a hélice ao longe passando, 4,5 s
        n = int(4.5 * TAXA)
        t = np.arange(n) / TAXA
        f = 88.0 * (1.03 - 0.06 * t / 4.5)  # Doppler leve: cai de tom
        fase = 2 * np.pi * np.cumsum(f) / TAXA
        motor = sum(np.sin(h * fase) / h for h in range(1, 9))
        helice = 0.62 + 0.38 * np.sin(2 * np.pi * 23.0 * t)
        ronco = passa_baixa(rng.standard_normal(n), 260.0) * 3.0
        som = passa_baixa((motor * helice + ronco) * 0.5, 1100.0)
        env = np.sin(np.pi * np.clip(t / 4.5, 0, 1)) ** 1.5
        return som * env
    if nome == 'sinalizador':  # estampido curto + chiado subindo, 1,1 s
        n = int(1.1 * TAXA)
        t = np.arange(n) / TAXA
        estampido = passa_baixa(rng.standard_normal(n), 3000.0) * envelope(n, 0.001, 0.025) * 2.5
        baque = np.sin(2 * np.pi * 110 * t) * envelope(n, 0.001, 0.06)
        assobio_corte = 1800.0 + 2600.0 * np.clip(t / 1.0, 0, 1)
        assobio = passa_alta(passa_baixa(rng.standard_normal(n), assobio_corte), 1200.0)
        env_ass = np.clip((t - 0.03) / 0.05, 0, 1) * np.exp(-np.clip(t - 0.08, 0, None) / 0.45)
        return estampido + baque + assobio * env_ass * 1.4
    if nome == 'braseiro':  # fogo pegando (fuuush) + estalos, 1,4 s
        n = int(1.4 * TAXA)
        t = np.arange(n) / TAXA
        corte = 250.0 + 2400.0 * np.exp(-((t - 0.22) / 0.16) ** 2)
        fuush = passa_baixa(rng.standard_normal(n), corte) * (np.clip(t / 0.18, 0, 1) * np.exp(-np.clip(t - 0.18, 0, None) / 0.35)) * 2.6
        estalos = np.zeros(n)
        for i in rng.integers(int(0.15 * TAXA), n - 200, 22):
            estalos[i:i + 80] += rng.uniform(0.3, 0.9) * np.exp(-np.arange(80) / 12.0) * rng.choice([-1, 1])
        return fuush + 0.7 * passa_alta(estalos, 900.0) * np.exp(-t / 0.8)
    if nome == 'bolhas':  # falta de ar: bolhas escapando + engasgo abafado, 1,2 s
        n = int(1.2 * TAXA)
        t = np.arange(n) / TAXA
        bolhas = sum(bolha(rng, n, rng.uniform(0.0, 0.9), rng.uniform(260, 900), rng.uniform(0.04, 0.1)) * rng.uniform(0.3, 0.8)
                     for _ in range(18))
        abafado = passa_baixa(rng.standard_normal(n), 380.0) * envelope(n, 0.05, 0.3) * 2.0
        return bolhas + abafado
    raise ValueError('síntese desconhecida: ' + nome)


def gravar_wav(caminho, x):
    x = np.asarray(x, dtype=np.float64)
    pico = np.max(np.abs(x)) or 1.0
    x = x / pico * 10 ** (-1.0 / 20)  # -1 dB
    x[-int(0.01 * TAXA):] *= np.linspace(1, 0, int(0.01 * TAXA))
    dados = (x * 32767).astype('<i2').tobytes()
    with wave.open(caminho, 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(TAXA)
        w.writeframes(dados)


def pico_db(caminho, filtro):
    r = subprocess.run(['ffmpeg', '-hide_banner', '-nostats', '-i', caminho, '-af', filtro + 'volumedetect', '-f', 'null', '-'],
                       capture_output=True, text=True)
    for linha in r.stderr.splitlines():
        if 'max_volume' in linha:
            return float(linha.split(':')[1].replace('dB', '').strip())
    raise RuntimeError('sem pico: ' + caminho)


def para_ogg(origem, destino, filtro=''):
    base = filtro + (',' if filtro else '')
    base += 'silenceremove=start_periods=1:start_threshold=-55dB,aformat=channel_layouts=mono,aresample=%d,' % TAXA
    ganho = -1.0 - pico_db(origem, base)
    af = base + 'volume=%.2fdB' % ganho
    r = subprocess.run(['ffmpeg', '-hide_banner', '-loglevel', 'error', '-y', '-i', origem, '-af', af, '-ac', '1', '-ar', str(TAXA),
                        '-c:a', 'libvorbis', '-q:a', '5', destino], capture_output=True, text=True)
    if r.returncode != 0:
        raise RuntimeError(r.stderr)


def main():
    os.makedirs(SAIDA, exist_ok=True)
    for f in os.listdir(SAIDA):  # refaz do zero (os .meta ficam: o GUID se mantém se o nome se mantiver)
        if f.endswith('.ogg') and f.rsplit('_', 1)[0] not in SONS:
            print('AVISO: sobra fora da tabela:', f)
    total = 0
    with tempfile.TemporaryDirectory() as tmp:
        for id_, fontes in SONS.items():
            for n, fonte in enumerate(fontes, 1):
                destino = os.path.join(SAIDA, '%s_%d.ogg' % (id_, n))
                if fonte.startswith('sintese:'):
                    wav = os.path.join(tmp, id_ + '.wav')
                    gravar_wav(wav, sintese(fonte.split(':', 1)[1]))
                    para_ogg(wav, destino)
                else:
                    arquivo, _, filtro = fonte.partition('|')
                    origem = os.path.join(PACOTES, arquivo.replace('/', os.sep))
                    if not os.path.isfile(origem):
                        sys.exit('FALTA o pacote/arquivo: ' + origem)
                    para_ogg(origem, destino, filtro)
                total += os.path.getsize(destino)
    print('sons: %d eventos, %d arquivos, %.0f KB' % (len(SONS), sum(len(v) for v in SONS.values()), total / 1024))


if __name__ == '__main__':
    main()

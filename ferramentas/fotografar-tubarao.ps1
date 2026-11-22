# fotografar-tubarao.ps1 — sequência do tubarão (Frente 2-A): rodeando, atacando a borda e recuando.
#
# Como usar (na pasta C:\RAFT-MOBILE, Unity Hub aberto e o editor fechado):
#   powershell -ExecutionPolicy Bypass -File ferramentas\fotografar-tubarao.ps1
#
# Abre a cena de estresse, fotografa ~190 quadros de uma câmera alta (Capturas\tubarao-AAAAMMDD-HHMMSS\)
# e monta tubarao.gif (animação) e tubarao-prancha.png (quadros escolhidos com o estado escrito embaixo).
# Precisa do Python com Pillow. Código de saída: 0 = pronto · 1 = falhou · 3 = problema no script.

. (Join-Path $PSScriptRoot '_comum.ps1')

try {
    Write-Titulo 'Fotógrafo do tubarão'
    $argumentos = @('-buildTarget', 'Android', '-executeMethod', 'Jogo.Ferramentas.FotografoAutomatico.TirarSequenciaTubarao')
    $r = Invoke-UnityBatch -NomeLog 'fotografar-tubarao.log' -Argumentos $argumentos -ComGraficos
    Write-Host "O Unity terminou em $($r.Segundos) s (código $($r.Codigo))."
    $msgs = Read-MensagensCompilacao -CaminhoLog $r.Log
    Write-Mensagens $msgs.Erros 'ERRO' Red
    $msgs.Linhas | Where-Object { $_.StartsWith('[FotografoTubarao]') } | Select-Object -Unique | ForEach-Object { Write-Host "  $_" }

    $pasta = Get-ChildItem (Join-Path $Raiz 'Capturas') -Directory -Filter 'tubarao-*' | Sort-Object Name | Select-Object -Last 1
    if ($r.Codigo -ne 0 -or $null -eq $pasta) { Write-Host 'A sequência não saiu.' -ForegroundColor Red; Write-FimDoLog $msgs.Linhas 20; exit 1 }

    $script = @'
import sys, glob, os
from PIL import Image, ImageDraw
pasta = sys.argv[1]
quadros = sorted(glob.glob(os.path.join(pasta, '[0-9][0-9][0-9]_*.png')))
if not quadros: sys.exit(1)
gif = []
for q in quadros:
    im = Image.open(q).convert('RGB').resize((780, 360))
    d = ImageDraw.Draw(im)
    nome = os.path.basename(q)[:-4].split('_', 1)[1]
    d.rectangle((0, 0, 330, 22), fill=(0, 0, 0))
    d.text((6, 5), nome, fill=(255, 255, 255))
    gif.append(im)
gif[0].save(os.path.join(pasta, 'tubarao.gif'), save_all=True, append_images=gif[1:], duration=200, loop=0)
escolhidos = gif[::max(1, len(gif) // 18)][:18]
cols = 3
linhas = (len(escolhidos) + cols - 1) // cols
prancha = Image.new('RGB', (cols * 520, linhas * 240), (20, 20, 24))
for i, im in enumerate(escolhidos):
    prancha.paste(im.resize((520, 240)), ((i % cols) * 520, (i // cols) * 240))
prancha.save(os.path.join(pasta, 'tubarao-prancha.png'))
print(len(quadros))
'@
    $arquivoPy = Join-Path $env:TEMP 'montar-tubarao.py'
    [IO.File]::WriteAllText($arquivoPy, $script, (New-Object Text.UTF8Encoding $false))
    $n = & python -I $arquivoPy $pasta.FullName
    if ($LASTEXITCODE -ne 0) { Write-Host 'Os quadros saíram, mas o GIF não (precisa do Python com Pillow).' -ForegroundColor Red; exit 1 }
    Write-Host "$n quadros. GIF: $(Join-Path $pasta.FullName 'tubarao.gif')" -ForegroundColor Green
    Write-Host "Prancha: $(Join-Path $pasta.FullName 'tubarao-prancha.png')" -ForegroundColor Green
    exit 0
} catch {
    Write-Host ''
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}

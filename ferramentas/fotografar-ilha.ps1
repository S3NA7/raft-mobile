# fotografar-ilha.ps1 — fotografa a ilha temática (E5 em diante) carregada perto da jangada, no jogo.
#
# Como usar (na pasta C:\RAFT-MOBILE, Unity Hub aberto e o editor fechado):
#   powershell -ExecutionPolicy Bypass -File ferramentas\fotografar-ilha.ps1 [-Bioma caverna]
# Resultado: Capturas\ilha-AAAAMMDD-HHMMSS\ (9 fotos) e ilha-prancha.png.

param(
    [string]$Bioma = '',   # ex.: -Bioma caverna (sem nada: a próxima ilha da fila)
    [ValidateSet('', 'Baixo', 'Medio', 'Alto')][string]$Perfil = ''   # perfil de qualidade fixo na foto
)

. (Join-Path $PSScriptRoot '_comum.ps1')
$env:JOGO_BIOMA_FOTO = $Bioma
$env:JOGO_PERFIL_FOTO = $Perfil

try {
    Write-Titulo 'Fotógrafo da ilha temática'
    $argumentos = @('-buildTarget', 'Android', '-executeMethod', 'Jogo.Ferramentas.FotografoAutomatico.TirarIlhaTematica')
    $r = Invoke-UnityBatch -NomeLog 'fotografar-ilha.log' -Argumentos $argumentos -ComGraficos
    Write-Host "O Unity terminou em $($r.Segundos) s (código $($r.Codigo))."
    $msgs = Read-MensagensCompilacao -CaminhoLog $r.Log
    Write-Mensagens $msgs.Erros 'ERRO' Red
    $msgs.Linhas | Where-Object { $_.StartsWith('[FotografoIlha]') -or $_.StartsWith('[SistemaIlhas]') } | Select-Object -Unique | ForEach-Object { Write-Host "  $_" }
    $pasta = Get-ChildItem (Join-Path $Raiz 'Capturas') -Directory -Filter 'ilha-*' | Sort-Object Name | Select-Object -Last 1
    if ($r.Codigo -ne 0 -or $null -eq $pasta) { Write-Host 'As fotos da ilha não saíram.' -ForegroundColor Red; Write-FimDoLog $msgs.Linhas 25; exit 1 }
    $script = @'
import sys, glob, os
from PIL import Image
pasta = sys.argv[1]
fs = sorted(glob.glob(os.path.join(pasta, '*.png')))
fs = [f for f in fs if not f.endswith('prancha.png')]
ims = [Image.open(f).convert('RGB').resize((780, 360)) for f in fs]
cols = 3
linhas = (len(ims) + cols - 1) // cols
out = Image.new('RGB', (cols * 780, linhas * 360), (20, 20, 24))
for i, im in enumerate(ims): out.paste(im, ((i % cols) * 780, (i // cols) * 360))
out.save(os.path.join(pasta, 'ilha-prancha.png'))
print(len(ims))
'@
    $arquivoPy = Join-Path $env:TEMP 'montar-ilha.py'
    [IO.File]::WriteAllText($arquivoPy, $script, (New-Object Text.UTF8Encoding $false))
    $n = & python -I $arquivoPy $pasta.FullName
    Write-Host "$n fotos. Prancha: $(Join-Path $pasta.FullName 'ilha-prancha.png')" -ForegroundColor Green
    exit 0
} catch {
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}

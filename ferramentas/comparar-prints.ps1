# comparar-prints.ps1 — monta uma imagem "ANTES | DEPOIS" lado a lado para cada vista (P0-03).
#
# Como usar (na pasta C:\RAFT-MOBILE):
#   powershell -ExecutionPolicy Bypass -File ferramentas\comparar-prints.ps1            monta as comparações
#   powershell -ExecutionPolicy Bypass -File ferramentas\comparar-prints.ps1 -Aprovar   os prints atuais viram o novo "antes"
#
# - "Depois" = Capturas\ultimas\ (o fotografar.ps1 grava ali e já chama este script no fim).
# - "Antes"  = Capturas\antes\ (os últimos prints aprovados pelo Arthur).
# - Resultado: Capturas\comparar\<vista>.png (2340 px de largura: cada lado com metade do tamanho)
#   e Capturas\comparar\todas.png (todas as vistas numa imagem só, uma embaixo da outra).
# Use -Aprovar SÓ depois que o Arthur aprovar os prints (num portão 🚦).
# Código de saída: 0 = deu certo · 1 = falhou · 3 = problema no script.

param([switch]$Aprovar)

. (Join-Path $PSScriptRoot '_comum.ps1')
Add-Type -AssemblyName System.Drawing

$ultimas = Join-Path $Raiz 'Capturas\ultimas'
$antes = Join-Path $Raiz 'Capturas\antes'
$saida = Join-Path $Raiz 'Capturas\comparar'

function Get-DataDosPrints([string]$pasta) {
    $marca = Join-Path $pasta 'data.txt'
    if (Test-Path $marca) { return (Get-Content $marca -Encoding UTF8 -TotalCount 1) }
    $primeiro = Get-ChildItem $pasta -Filter '*.png' -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -First 1
    if ($primeiro) { return $primeiro.LastWriteTime.ToString('dd/MM/yyyy HH:mm') }
    return '?'
}

function New-Comparacao([string]$arquivoAntes, [string]$arquivoDepois, [string]$nome, [string]$dataAntes, [string]$dataDepois) {
    $lado = 1170; $alturaFoto = 540; $faixa = 56; $vao = 8
    $largura = $lado * 2 + $vao
    $imagem = New-Object System.Drawing.Bitmap $largura, ($alturaFoto + $faixa)
    $g = [System.Drawing.Graphics]::FromImage($imagem)
    $descartar = New-Object System.Collections.Generic.List[System.IDisposable]
    try {
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
        $g.Clear([System.Drawing.Color]::FromArgb(24, 24, 28))
        $fonte = New-Object System.Drawing.Font 'Segoe UI', 17, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
        $fonteNome = New-Object System.Drawing.Font 'Segoe UI', 15, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
        $branco = [System.Drawing.Brushes]::White # pincel compartilhado do sistema: não descartar
        $cinza = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(170, 170, 180))
        $corAntes = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(205, 120, 70))
        $corDepois = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(90, 190, 120))
        $corVazio = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(45, 45, 52))
        foreach ($objeto in @($fonte, $fonteNome, $cinza, $corAntes, $corDepois, $corVazio)) { $descartar.Add($objeto) }

        $xDepois = $lado + $vao
        $g.FillRectangle($corAntes, 0, 0, 8, $faixa)
        $g.DrawString("ANTES  ·  $dataAntes", $fonte, $branco, 18, 8)
        $g.DrawString($nome, $fonteNome, $cinza, 18, 31)
        $g.FillRectangle($corDepois, $xDepois, 0, 8, $faixa)
        $g.DrawString("DEPOIS  ·  $dataDepois", $fonte, $branco, ($xDepois + 18), 8)
        $g.DrawString($nome, $fonteNome, $cinza, ($xDepois + 18), 31)

        foreach ($par in @(@($arquivoAntes, 0), @($arquivoDepois, $xDepois))) {
            $caminho = $par[0]; $x = $par[1]
            if ($caminho -and (Test-Path $caminho)) {
                $foto = [System.Drawing.Image]::FromFile($caminho)
                try { $g.DrawImage($foto, $x, $faixa, $lado, $alturaFoto) } finally { $foto.Dispose() }
            } else {
                $g.FillRectangle($corVazio, $x, $faixa, $lado, $alturaFoto)
                $g.DrawString('(ainda sem print aprovado desta vista)', $fonte, $cinza, ($x + 380), ($faixa + 255))
            }
        }
    } finally {
        $g.Dispose()
        foreach ($objeto in $descartar) { $objeto.Dispose() }
    }
    return $imagem
}

try {
    if ($Aprovar) {
        Write-Titulo 'Aprovar prints'
        $prints = @(Get-ChildItem $ultimas -Filter '*.png' -ErrorAction SilentlyContinue)
        if ($prints.Count -eq 0) { Write-Host "Não há prints em $ultimas." -ForegroundColor Red; exit 1 }
        $data = Get-DataDosPrints $ultimas
        if (Test-Path $antes) {
            # Guarda o "antes" anterior, para nunca perder um aprovado.
            $guardar = Join-Path $Raiz ('Capturas\aprovadas-ate-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
            Move-Item $antes $guardar
            Write-Host "O 'antes' anterior foi guardado em $guardar" -ForegroundColor DarkGray
        }
        New-Item -ItemType Directory -Force $antes | Out-Null
        $prints | ForEach-Object { Copy-Item $_.FullName (Join-Path $antes $_.Name) }
        [IO.File]::WriteAllText((Join-Path $antes 'data.txt'), $data, (New-Object Text.UTF8Encoding $true))
        Write-Host "$($prints.Count) prints de $data viraram o novo 'antes' ($antes)." -ForegroundColor Green
        exit 0
    }

    Write-Titulo 'Comparar prints (antes | depois)'
    $depois = @(Get-ChildItem $ultimas -Filter '*.png' -ErrorAction SilentlyContinue | Sort-Object Name)
    if ($depois.Count -eq 0) { Write-Host "Não há prints em $ultimas. Rode antes o fotografar.ps1." -ForegroundColor Red; exit 1 }
    if (-not (Test-Path $antes)) { Write-Host "Ainda não há 'antes' aprovado ($antes): o lado esquerdo fica vazio." -ForegroundColor Yellow }
    $dataAntes = if (Test-Path $antes) { Get-DataDosPrints $antes } else { '-' }
    $dataDepois = Get-DataDosPrints $ultimas

    if (Test-Path $saida) { Remove-Item (Join-Path $saida '*.png') -ErrorAction SilentlyContinue }
    New-Item -ItemType Directory -Force $saida | Out-Null
    $feitas = New-Object System.Collections.Generic.List[string]
    foreach ($print in $depois) {
        $nome = [IO.Path]::GetFileNameWithoutExtension($print.Name)
        $imagem = New-Comparacao (Join-Path $antes $print.Name) $print.FullName $nome $dataAntes $dataDepois
        try {
            $destino = Join-Path $saida $print.Name
            $imagem.Save($destino, [System.Drawing.Imaging.ImageFormat]::Png)
            $feitas.Add($destino)
        } finally { $imagem.Dispose() }
    }

    # Todas numa imagem só (uma embaixo da outra), para ver o conjunto de uma vez.
    $primeira = [System.Drawing.Image]::FromFile($feitas[0])
    $largura = $primeira.Width; $altura = $primeira.Height
    $primeira.Dispose()
    $todas = New-Object System.Drawing.Bitmap $largura, ($altura * $feitas.Count)
    $g = [System.Drawing.Graphics]::FromImage($todas)
    try {
        for ($i = 0; $i -lt $feitas.Count; $i++) {
            $parte = [System.Drawing.Image]::FromFile($feitas[$i])
            try { $g.DrawImage($parte, 0, $altura * $i, $largura, $altura) } finally { $parte.Dispose() }
        }
    } finally { $g.Dispose() }
    $todas.Save((Join-Path $saida 'todas.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    $todas.Dispose()

    $feitas | ForEach-Object { Write-Host "  $_" }
    Write-Host "$($feitas.Count) comparações prontas em $saida (e todas.png)." -ForegroundColor Green
    exit 0
} catch {
    Write-Host ''
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}

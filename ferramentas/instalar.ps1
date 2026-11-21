# instalar.ps1 — instala o APK de teste no celular pelo cabo USB e abre o jogo.
#
# Como usar (na pasta C:\RAFT-MOBILE):
#   powershell -ExecutionPolicy Bypass -File ferramentas\instalar.ps1
#   ... -Apk caminho\outro.apk     instala outro APK (padrão: Builds\jogo-teste.apk)
#   ... -Serial R5CX...            escolhe o aparelho quando houver mais de um
#   ... -NaoAbrir                  só instala, sem abrir o jogo
#   ... -Reinstalar                desinstala antes (APAGA o save do jogo no celular)
#
# Precisa: Depuração USB ligada no celular e este computador autorizado (passo a passo no NOTAS.md).
# Código de saída: 0 = instalado · 1 = a instalação falhou · 3 = problema no script · 4 = falta algo no celular.

param(
    [string]$Apk,
    [string]$Serial,
    [switch]$NaoAbrir,
    [switch]$Reinstalar
)

. (Join-Path $PSScriptRoot '_comum.ps1')

# Falhas comuns do Android na instalação, explicadas em português.
$ExplicacaoFalhas = [ordered]@{
    'INSTALL_FAILED_UPDATE_INCOMPATIBLE' = 'Já existe no celular uma versão do jogo assinada de outro jeito. Rode de novo com -Reinstalar (atenção: apaga o save do jogo no celular).'
    'INSTALL_FAILED_VERSION_DOWNGRADE'   = 'O celular tem uma versão mais nova do jogo. Rode de novo com -Reinstalar (atenção: apaga o save do jogo no celular).'
    'INSTALL_FAILED_INSUFFICIENT_STORAGE' = 'Falta espaço no celular. Libere espaço e rode de novo.'
    'INSTALL_FAILED_USER_RESTRICTED'     = 'O celular recusou instalar pelo cabo. Se aparecer uma pergunta na tela do celular, toque em Instalar. Confira também se a Proteção automática (Auto Blocker) está desligada.'
    'INSTALL_FAILED_ABORTED'             = 'A instalação foi cancelada na tela do celular. Rode de novo e aceite no celular.'
    'INSTALL_CANCELED_BY_USER'           = 'A instalação foi cancelada na tela do celular. Rode de novo e aceite no celular.'
    'INSTALL_FAILED_NO_MATCHING_ABIS'    = 'O APK não serve para o processador deste celular (o jogo é só ARM64).'
    'INSTALL_PARSE_FAILED'               = 'O APK está estragado. Gere de novo com ferramentas\gerar-apk.ps1.'
}

try {
    Write-Titulo 'Instalar no celular'
    if (-not $Apk) { $Apk = $ApkTeste }
    if (-not (Test-Path $Apk)) {
        Write-Host "Não achei o APK: $Apk" -ForegroundColor Red
        Write-Host 'Gere primeiro com: powershell -ExecutionPolicy Bypass -File ferramentas\gerar-apk.ps1'
        exit 3
    }
    $Apk = (Resolve-Path $Apk).Path
    # O identificador vem de dentro do próprio APK: assim abrir/desinstalar nunca mexe em outro app.
    $pacote = Get-PacoteDoApk $Apk
    Write-Host "App: $pacote"

    $celular = Select-Celular $Serial
    if (-not $celular) { exit 4 }
    $modelo = (Invoke-Adb @('-s', $celular, 'shell', 'getprop', 'ro.product.model')).Texto
    $android = (Invoke-Adb @('-s', $celular, 'shell', 'getprop', 'ro.build.version.release')).Texto
    Write-Host "Celular: $modelo (Android $android, serial $celular)"

    if ($Reinstalar) {
        Write-Host "Desinstalando a versão antiga ($pacote) — o save do jogo no celular será apagado..." -ForegroundColor Yellow
        $d = Invoke-Adb @('-s', $celular, 'uninstall', $pacote)
        if ($d.Texto -notmatch '(?m)^Success\s*$') {
            # Só segue se o app realmente não estiver instalado.
            $lista = Invoke-Adb @('-s', $celular, 'shell', 'pm', 'list', 'packages', $pacote)
            if ($lista.Codigo -ne 0 -or $lista.Texto -match "(?m)^package:$([regex]::Escape($pacote))\s*$") {
                Write-Host 'Não consegui desinstalar a versão antiga. Desinstale pelo celular e rode de novo.' -ForegroundColor Red
                Write-Host "  Mensagem original: $($d.Texto)" -ForegroundColor DarkGray
                exit 1
            }
            Write-Host '  O jogo não estava instalado; seguindo.' -ForegroundColor DarkGray
        } else {
            Write-Host '  Desinstalado.' -ForegroundColor DarkGray
        }
    }

    $mb = [Math]::Round((Get-Item $Apk).Length / 1MB, 1)
    Write-Host "Instalando $Apk ($mb MB)..."
    $r = Invoke-Adb @('-s', $celular, 'install', '-r', $Apk) -SegundosLimite 600

    if ($r.Codigo -ne 0 -or $r.Texto -notmatch '(?m)^Success\s*$') {
        Write-Host ''
        Write-Host 'A instalação FALHOU.' -ForegroundColor Red
        $explicou = $false
        foreach ($codigo in $ExplicacaoFalhas.Keys) {
            if ($r.Texto.Contains($codigo)) {
                Write-Host "  O que aconteceu: $($ExplicacaoFalhas[$codigo])"
                $explicou = $true
                break
            }
        }
        if (-not $explicou) { Write-Host '  Motivo não reconhecido. Mensagem original abaixo.' }
        Write-Host "  Mensagem original: $($r.Texto)" -ForegroundColor DarkGray
        exit 1
    }
    Write-Host 'Instalado.' -ForegroundColor Green

    if (-not $NaoAbrir) {
        $a = Invoke-Adb @('-s', $celular, 'shell', 'monkey', '-p', $pacote, '-c', 'android.intent.category.LAUNCHER', '1')
        if ($a.Texto -match 'Events injected: 1') {
            Write-Host 'Jogo aberto no celular.' -ForegroundColor Green
        } else {
            Write-Host 'Instalou, mas não consegui abrir o jogo sozinho. Abra pelo ícone no celular.' -ForegroundColor Yellow
            Write-Host "  Mensagem original: $($a.Texto)" -ForegroundColor DarkGray
        }
    }
    exit 0
} catch {
    Write-Host ''
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}

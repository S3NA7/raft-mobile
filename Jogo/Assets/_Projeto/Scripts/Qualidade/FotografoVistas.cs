using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Jogador;
using Jogo.Mundo;
using Jogo.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Tira os prints das vistas de referência (seção 4.10 do plano e P0-02 do polimento) com o
    /// jogo rodando: posiciona a câmera, ajusta a hora do dia, liga/desliga a chuva e os andares
    /// provisórios da cena de estresse, renderiza em 2340×1080 (tela do S24 FE deitada) e salva PNG
    /// em Capturas\AAAAMMDD-HHMMSS\ (e uma cópia em Capturas\ultimas\).
    /// Roda pelo Editor/ExecutorNoPlay.cs (menu do FotografoAutomatico ou ferramentas\fotografar.ps1).
    ///
    /// As vistas 01 a 06 mostram só o mundo (sem interface nem mão), para avaliar o visual.
    /// As vistas 07 a 09 mostram o que o jogador vê: mundo, mão e interface (HUD), com a mochila
    /// aberta ou o modo construção com o fantasma.
    /// </summary>
    public class FotografoVistas : TarefaDePlay
    {
        public const int LarguraPadrao = 2340;
        public const int Altura = 1080;

        /// <summary>
        /// Largura dos prints: 2340 (20:9, o S24 FE) ou a do argumento "-larguraFoto N" (P6-08: conferir a
        /// interface em 16:9 = 1920 e 21:9 = 2520). Fora do padrão, a cópia vai para Capturas\ultimas-N.
        /// </summary>
        public static int Largura
        {
            get
            {
                if (largura > 0) return largura;
                largura = LarguraPadrao;
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                    if (args[i] == "-larguraFoto" && int.TryParse(args[i + 1], out int valor) && valor >= 800 && valor <= 4096)
                        largura = valor;
                return largura;
            }
        }
        private static int largura;

        private enum Painel { Nenhum, Mochila, Construcao, Diario, Fabricar, Bau, Configuracoes }

        private struct Vista
        {
            public string arquivo;
            public float hora;      // 0 = meia-noite, 0,5 = meio-dia, 0,75 = pôr do sol
            public bool chuva;
            public bool andares;
            public bool comInterface;
            public Painel painel;
            public ModoFotoHUD modoHud;
            public string ferramenta; // item na mão (vazio = gancho)
            public bool extremo;      // V1-05: botões no máximo, canhoto e campo de visão de 85°
        }

        // A ordem e os nomes seguem a seção 4.10 do plano (01 a 06) e o P0-02 do polimento (07 a 09).
        private static readonly Vista[] Vistas =
        {
            new Vista { arquivo = "01-conves-meio-dia", hora = 0.5f },
            new Vista { arquivo = "02-ilha-por-do-sol", hora = 0.74f },
            new Vista { arquivo = "03-noite-na-jangada", hora = 0.02f },
            new Vista { arquivo = "04-mergulho", hora = 0.5f },
            new Vista { arquivo = "05-tempestade", hora = 0.56f, chuva = true },
            new Vista { arquivo = "06-jangada-de-fora", hora = 0.62f },
            new Vista { arquivo = "10-linha-dagua-nadando", hora = 0.5f },   // M1-12
            new Vista { arquivo = "11-embaixo-jangada-perto", hora = 0.5f }, // M1-12
            new Vista { arquivo = "07-hud-em-jogo", hora = 0.42f, comInterface = true },
            new Vista { arquivo = "08-mochila-aberta", hora = 0.42f, comInterface = true, painel = Painel.Mochila },
            new Vista { arquivo = "09-construcao-fantasma", hora = 0.42f, comInterface = true, painel = Painel.Construcao },
            // M3-02: tudo do topo aceso ao mesmo tempo (prova de que nada se sobrepõe) e o diário aberto.
            new Vista { arquivo = "12-hud-cheia-perigo", hora = 0.42f, comInterface = true, modoHud = ModoFotoHUD.Perigo },
            new Vista { arquivo = "13-hud-cheia-combate", hora = 0.42f, comInterface = true, modoHud = ModoFotoHUD.Combate },
            new Vista { arquivo = "14-diario-aberto", hora = 0.42f, comInterface = true, painel = Painel.Diario },
            // A8-01: a tocha presa à mão, fora dos botões, com a luz dela no convés à noite.
            new Vista { arquivo = "15-tocha-na-mao-noite", hora = 0.02f, comInterface = true, ferramenta = "tocha" },
            // FIX-04 e fase 1: aba Fabricar, baú aberto, configurações e o extremo dos controles.
            new Vista { arquivo = "16-fabricar", hora = 0.42f, comInterface = true, painel = Painel.Fabricar },
            new Vista { arquivo = "17-bau-aberto", hora = 0.42f, comInterface = true, painel = Painel.Bau },
            new Vista { arquivo = "18-configuracoes", hora = 0.42f, comInterface = true, painel = Painel.Configuracoes },
            new Vista { arquivo = "19-canhoto-botoes-grandes", hora = 0.42f, comInterface = true, extremo = true },
        };

        public static int QuantidadeVistas => Vistas.Length;

        // Itens da mochila nas vistas com interface (a cena de estresse começa sem save, com a mochila vazia).
        private static readonly (string id, int quantidade)[] ItensDaFoto =
        {
            ("tabua", 14), ("plastico", 9), ("folha", 7), ("corda", 3), ("copo", 1),
        };

        // Depois de uma vista submersa a câmera "sai da água" e as gotas na lente aparecem na foto seguinte
        // (A8-09: era o que sujava a 07). O fotógrafo espera as gotas sumirem, como o jogador veria.
        private const float EsperaDasGotas = 4f;
        private static bool Submersa(string vista) => vista == "04-mergulho" || vista == "10-linha-dagua-nadando"
            || vista == "11-embaixo-jangada-perto";

        // Camada só da interface durante as fotos (a camada 5 do Unity se chama "UI").
        private const int CamadaInterface = 5;

        private Camera cameraInterface;
        private RenderTexture texturaInterface;
        private Canvas canvasHud;
        private Camera cameraPrincipal;
        private int mascaraOriginal;
        private GameObject ajudaEditor;
        private readonly List<(GameObject objeto, int camada)> camadasOriginais = new List<(GameObject, int)>();

        private IEnumerator Start()
        {
            string pasta = Path.Combine(PastaCapturas, DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            // Espera a cena de estresse se montar e a água assentar.
            yield return new WaitForSeconds(2f);

            Partida partida = Partida.Instancia;
            Jangada jangada = FindAnyObjectByType<Jangada>();
            Camera camera = Camera.main;
            HUD hud = FindAnyObjectByType<HUD>();
            if (partida == null || jangada == null || camera == null || hud == null)
            {
                Terminar(false, "faltou Partida, Jangada, HUD ou câmera na cena");
                yield break;
            }

            // A câmera passa a ser do fotógrafo: o jogador para de mexer nela, e a mão/ferramenta some
            // (volta nas vistas com interface).
            JogadorControle controle = FindAnyObjectByType<JogadorControle>();
            Vector3 posicaoCabecaParaNado = camera.transform.localPosition;
            if (controle != null) controle.enabled = false;

            // Perfil de qualidade fixo (fotografar.ps1 -Perfil Baixo|Medio|Alto): o plano pede conferir o Baixo.
            string perfilFoto = Environment.GetEnvironmentVariable("JOGO_PERFIL_FOTO");
            if (!string.IsNullOrEmpty(perfilFoto) && GerenciadorQualidade.Instancia != null)
            {
                GerenciadorQualidade.Instancia.DefinirModo(false, perfilFoto == "Baixo" ? 0 : perfilFoto == "Medio" ? 1 : 2);
                Debug.Log($"[FotografoVistas] perfil fixo: {perfilFoto}");
                yield return null;
            }
            Renderer[] mao = camera.GetComponentsInChildren<Renderer>();
            MostrarMao(mao, false);

            foreach ((string id, int quantidade) in ItensDaFoto) partida.Inventario.Adicionar(id, quantidade);
            FerramentasJogador ferramentas = FindAnyObjectByType<FerramentasJogador>();
            // O enquadramento da mão (A8-02) depende da proporção: a da foto, não a da janela do editor.
            camera.aspect = (float)Largura / Altura;
            bool saiuDaAgua = false;

            // A tempestade da vista 05 entra sem transição e sem relâmpago (prints sempre iguais).
            Tempestade tempestade = FindAnyObjectByType<Tempestade>();
            if (tempestade != null) tempestade.Relampagos = false;
            Ilha ilha = FindAnyObjectByType<Ilha>();
            Directory.CreateDirectory(pasta);
            var textura = new RenderTexture(Largura, Altura, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            int salvas = 0;
            bool interfacePronta = false;

            // try/finally: se algo der errado no meio, a HUD e as texturas voltam ao normal mesmo assim.
            try
            {
            foreach (Vista vista in Vistas)
            {
                partida.Estado.horaDoDia = vista.hora;
                if (tempestade != null) tempestade.Definir(vista.chuva ? 1f : 0f, imediato: true);
                MostrarAndares(jangada, vista.andares);
                if (vista.comInterface && !interfacePronta)
                {
                    PrepararInterface(hud, camera);
                    // M3-02: gráficos que pegam toque sem tratá-lo (roubam o toque da câmera e do joystick).
                    List<string> indevidos = HUD.ToquesIndevidos(hud.transform);
                    Debug.Log($"[FotografoVistas] toques indevidos na HUD: {indevidos.Count} {string.Join(", ", indevidos)}");
                    MostrarMao(mao, true);
                    interfacePronta = true;
                }
                AplicarExtremo(vista.extremo);
                AbrirPainel(hud, vista.painel, partida, jangada);
                AplicarModoHud(hud, vista.modoHud);
                hud.ConcluirTransicoes(); // painéis deslizam (P6-07): no print, já abertos por inteiro
                if (ferramentas != null && !string.IsNullOrEmpty(vista.ferramenta))
                {
                    // Só entra na mochila na vista que usa (a foto da mochila continua igual).
                    if (!partida.Inventario.Tem(vista.ferramenta)) partida.Inventario.Adicionar(vista.ferramenta, 1);
                    ferramentas.Selecionar(vista.ferramenta);
                }

                if (vista.arquivo == "10-linha-dagua-nadando" && controle != null)
                {
                    yield return FotografarNado(camera, controle, jangada, ilha, textura,
                        Path.Combine(pasta, vista.arquivo + ".png"), posicaoCabecaParaNado);
                    salvas++;
                    saiuDaAgua = true;
                    continue;
                }
                if (saiuDaAgua && !Submersa(vista.arquivo))
                {
                    PosicionarCamera(camera, vista.arquivo, jangada, ilha);
                    yield return new WaitForSeconds(EsperaDasGotas);
                }
                saiuDaAgua = Submersa(vista.arquivo);

                // Alguns quadros para o ciclo do dia aplicar a luz, a chuva começar a cair, o fantasma
                // seguir a mira e a interface se ajustar ao tamanho da foto.
                for (int i = 0; i < 6; i++)
                {
                    yield return null;
                    PosicionarCamera(camera, vista.arquivo, jangada, ilha);
                }
                // A luz ambiente da hora nova é recalculada pelo editor em alguns quadros: na primeira vista
                // depois de abrir a cena ela ainda vinha da hora anterior (prints com cores marrons).
                DynamicGI.UpdateEnvironment();
                if (salvas == 0)
                {
                    // Aquecimento: a primeira renderização é descartada (shaders e luz ambiente prontos).
                    Renderizar(camera, textura);
                    yield return new WaitForSeconds(1f);
                    PosicionarCamera(camera, vista.arquivo, jangada, ilha);
                }
                if (vista.chuva || !string.IsNullOrEmpty(vista.ferramenta)) yield return new WaitForSeconds(1.2f);
                PosicionarCamera(camera, vista.arquivo, jangada, ilha);

                Light sol = RenderSettings.sun;
                if (sol != null)
                    Debug.Log($"[FotografoVistas] {vista.arquivo}: luz {sol.color} x{sol.intensity:0.00} rotação {sol.transform.eulerAngles} " +
                              $"neblina {RenderSettings.fogColor} {RenderSettings.fogStartDistance:0}-{RenderSettings.fogEndDistance:0} m " +
                              $"ambiente {RenderSettings.ambientSkyColor} água {Shader.GetGlobalColor("_AguaRasa")} / {Shader.GetGlobalColor("_AguaFunda")} " +
                              $"horizonte {Shader.GetGlobalColor("_HorizonteCor")}");
                Renderizar(camera, textura);
                if (!string.IsNullOrEmpty(vista.ferramenta) && ferramentas != null)
                {
                    Transform naMao = ferramentas.PontoDaFerramenta(vista.ferramenta);
                    Debug.Log($"[FotografoVistas] {vista.arquivo}: {vista.ferramenta} na mão={(ferramentas.Selecionada == vista.ferramenta)}, " +
                              $"visível={(naMao != null && naMao.gameObject.activeInHierarchy)}, " +
                              $"ponto da mão na tela={(naMao != null ? camera.WorldToViewportPoint(naMao.position).ToString("0.00") : "?")}");
                }
                Texture2D foto = Ler(textura);
                if (vista.comInterface) SobreporInterface(foto);
                File.WriteAllBytes(Path.Combine(pasta, vista.arquivo + ".png"), foto.EncodeToPNG());
                Destroy(foto);
                salvas++;
            }
            }
            finally
            {
                if (ferramentas != null) ferramentas.Selecionar("gancho");
                camera.ResetAspect();
                AplicarExtremo(false);
                AbrirPainel(hud, Painel.Nenhum, partida, jangada);
                hud.FotoLimpar();
                DesfazerInterface();
                textura.Release();
                Destroy(textura);
            }

            // Cópia em "ultimas", para achar sempre no mesmo lugar.
            string ultimas = Path.Combine(PastaCapturas, Largura == LarguraPadrao ? "ultimas" : "ultimas-" + Largura);
            // Apaga só os arquivos (apagar a pasta falha se algum programa estiver "dentro" dela).
            Directory.CreateDirectory(ultimas);
            foreach (string velho in Directory.GetFiles(ultimas, "*.png")) File.Delete(velho);
            foreach (string arquivo in Directory.GetFiles(pasta, "*.png")) File.Copy(arquivo, Path.Combine(ultimas, Path.GetFileName(arquivo)));

            Debug.Log($"[FotografoVistas] {salvas} prints salvos em {pasta}");
            Terminar(salvas == Vistas.Length, $"{salvas} prints em {pasta}");
        }

        /// <summary>Onde fica a câmera em cada vista, a partir do centro e da frente da jangada.</summary>
        private static void PosicionarCamera(Camera camera, string vista, Jangada jangada, Ilha ilha)
        {
            Vector3 centro = jangada.CentroMundo;
            Vector3 frente = jangada.transform.forward;
            frente.y = 0f;
            frente.Normalize();
            Vector3 lado = Quaternion.Euler(0f, 90f, 0f) * frente;
            Vector3 posicao;
            Vector3 alvo;

            switch (vista)
            {
                case "01-conves-meio-dia":
                    posicao = centro + Quaternion.Euler(0f, 30f, 0f) * frente * 6f + Vector3.up * 1.7f;
                    alvo = posicao + Quaternion.Euler(0f, 30f, 0f) * frente * 20f + Vector3.down * 2.5f;
                    break;
                case "02-ilha-por-do-sol":
                    Vector3 paraIlha = ilha != null ? ilha.transform.position - centro : frente;
                    paraIlha.y = 0f;
                    paraIlha.Normalize();
                    posicao = centro + paraIlha * 7f + Vector3.up * 2f;
                    alvo = (ilha != null ? ilha.transform.position : centro + paraIlha * 100f) + Vector3.up * 5f;
                    break;
                case "03-noite-na-jangada":
                    posicao = centro - frente * 5f + Vector3.up * 1.7f;
                    alvo = centro + frente * 4f + Vector3.up * 0.4f;
                    break;
                case "04-mergulho":
                    posicao = centro + frente * 10f + Vector3.down * 3f;
                    alvo = centro + Vector3.down * 0.5f;
                    break;
                case "10-linha-dagua-nadando":
                {
                    // Quatro metros fora da aresta frontal REAL, inclusive numa jangada retangular.
                    // O raio diagonal anterior podia cair ao lado/dentro da borda.
                    Rect limitesNado = jangada.Limites;
                    Vector3 bordaNado = jangada.transform.TransformPoint(new Vector3(
                        limitesNado.center.x, 0f, limitesNado.yMax));
                    Vector3 ponto = bordaNado + frente * 4f;
                    float yAgua = Ondas.Instancia != null ? Ondas.Instancia.AlturaEm(ponto) : 0f;
                    posicao = new Vector3(ponto.x, yAgua + 0.01f, ponto.z);
                    alvo = new Vector3(bordaNado.x, yAgua - 0.04f, bordaNado.z);
                    break;
                }
                case "11-embaixo-jangada-perto":
                {
                    // A8-07: 1,75 m abaixo do piso, uns 2,3 m para dentro da borda da frente e inclinada 35° para
                    // cima. Nesse ângulo a borda (clara, contra a superfície) cai no meio do quadro, com os
                    // flutuadores em cima. Antes a câmera olhava quase só a parede de tábuas.
                    const float profundidadeVista = 1.75f, inclinacaoVista = 35f;
                    Rect limitesBaixo = jangada.Limites;
                    float recuo = Mathf.Min(profundidadeVista / Mathf.Tan(inclinacaoVista * Mathf.Deg2Rad), limitesBaixo.height * 0.45f);
                    // No MEIO de uma célula: com número par de colunas, o centro da jangada cai na junta entre
                    // duas variantes de fundação (A a D, tábuas diferentes de propósito) e virava uma emenda no quadro.
                    var localBaixo = new Vector3(limitesBaixo.center.x + 0.01f, 0f, limitesBaixo.yMax - recuo);
                    localBaixo.x = jangada.PosicaoLocal(jangada.CelulaDaPosicaoLocal(localBaixo)).x;
                    Vector3 pontoBaixo = jangada.transform.TransformPoint(localBaixo);
                    float ondaBaixo = Ondas.Instancia != null ? Ondas.Instancia.AlturaEm(pontoBaixo) : 0f;
                    posicao = pontoBaixo;
                    posicao.y = Mathf.Min(pontoBaixo.y, ondaBaixo) - profundidadeVista;
                    alvo = posicao + frente * Mathf.Cos(inclinacaoVista * Mathf.Deg2Rad)
                        + Vector3.up * Mathf.Sin(inclinacaoVista * Mathf.Deg2Rad);
                    break;
                }
                case "06-jangada-de-fora":
                    posicao = centro + (frente + lado).normalized * 28f + Vector3.up * 12f;
                    alvo = centro + Vector3.up * 2f;
                    break;
                case "07-hud-em-jogo":
                case "08-mochila-aberta":
                case "12-hud-cheia-perigo":
                case "13-hud-cheia-combate":
                case "14-diario-aberto":
                case "15-tocha-na-mao-noite":
                case "16-fabricar":
                case "17-bau-aberto":
                case "18-configuracoes":
                case "19-canhoto-botoes-grandes":
                    // Em pé no convés, olhando o mar pela diagonal (como o jogador vê).
                    Vector3 diagonal = Quaternion.Euler(0f, -25f, 0f) * frente;
                    posicao = centro + diagonal * 2f + Vector3.up * 1.6f;
                    alvo = posicao + diagonal * 12f + Vector3.down * 2.2f;
                    break;
                case "09-construcao-fantasma":
                    // Na borda da jangada, mirando a primeira célula vazia à frente: o fantasma aparece nela.
                    Vector2Int ocupada = jangada.CelulaDaPosicaoLocal(jangada.transform.InverseTransformPoint(centro));
                    for (int i = 0; i < 64 && jangada.Ocupada(ocupada + Vector2Int.up); i++) ocupada += Vector2Int.up;
                    float t = jangada.TamanhoCelula;
                    Vector3 pe = jangada.PosicaoLocal(ocupada) + new Vector3(0.35f * t, 0f, -0.2f * t);
                    posicao = jangada.transform.TransformPoint(pe + Vector3.up * 1.6f);
                    alvo = jangada.transform.TransformPoint(jangada.PosicaoLocal(ocupada + Vector2Int.up));
                    break;
                default: // 05-tempestade
                    posicao = centro + frente * 6f + Vector3.up * 1.7f;
                    alvo = posicao + frente * 20f + Vector3.down * 1.5f;
                    break;
            }
            camera.transform.SetPositionAndRotation(posicao, Quaternion.LookRotation(alvo - posicao));
        }

        // Só a vista 10 usa o controlador real: a animação da janela Codex 3 recebe Nadando,
        // velocidade e comando de avanço. Não precisa de API fictícia nem reflexão no jogador.
        private static IEnumerator FotografarNado(Camera camera, JogadorControle controle, Jangada jangada,
            Ilha ilha, RenderTexture textura, string arquivo, Vector3 cabecaEmRepouso)
        {
            EntradaJogador entrada = FindAnyObjectByType<EntradaJogador>();
            bool entradaAtiva = entrada != null && entrada.enabled;
            bool controleAtivo = controle.enabled;
            Vector3 posicaoJogador = controle.transform.position;
            float yaw = controle.Yaw;
            Vector3 posicaoCamera = camera.transform.localPosition;
            Quaternion rotacaoCamera = camera.transform.localRotation;
            float fov = camera.fieldOfView;
            float aspecto = camera.aspect;
            Vector2 mover = Entrada.Mover;
            Vector2 olhar = Entrada.Olhar;
            Renderer[] bracos = camera.GetComponentsInChildren<Renderer>(true);
            var visibilidade = new bool[bracos.Length];
            for (int i = 0; i < bracos.Length; i++) visibilidade[i] = bracos[i].enabled;
            try
            {
                if (entrada != null) entrada.enabled = false;
                Entrada.CancelarAcaoPrincipal();
                Entrada.Atacar = Entrada.Interagir = Entrada.Pular = Entrada.PularSegurando = false;
                Entrada.Olhar = Vector2.zero;
                Entrada.Mover = Vector2.up;
                camera.aspect = (float)Largura / Altura;
                PosicionarCamera(camera, "10-linha-dagua-nadando", jangada, ilha);
                float rumo = camera.transform.eulerAngles.y;
                Vector3 pes = camera.transform.position - Quaternion.Euler(0f, rumo, 0f) * cabecaEmRepouso;
                camera.transform.localPosition = cabecaEmRepouso;
                controle.Teleportar(pes, rumo);
                controle.enabled = true;
                MostrarMao(bracos, true);
                // Dá tempo para guardar a ferramenta e completar a transição para a braçada.
                float tempo = 0f;
                while (tempo < 0.8f)
                {
                    yield return null;
                    tempo += Time.deltaTime;
                    PosicionarCamera(camera, "10-linha-dagua-nadando", jangada, ilha);
                }
                DynamicGI.UpdateEnvironment();
                // Usa a pose concluída no quadro anterior; WaitForEndOfFrame não roda em batchmode.
                yield return null;
                PosicionarCamera(camera, "10-linha-dagua-nadando", jangada, ilha);
                Renderizar(camera, textura);
                Texture2D foto = Ler(textura);
                try { File.WriteAllBytes(arquivo, foto.EncodeToPNG()); }
                finally { Destroy(foto); }
                Debug.Log($"[FotografoVistas] 10-linha-dagua-nadando: nado real={controle.Nadando}, câmera={camera.transform.position}, distância da aresta=4 m");
            }
            finally
            {
                controle.enabled = false;
                controle.Teleportar(posicaoJogador, yaw);
                camera.transform.localPosition = posicaoCamera;
                camera.transform.localRotation = rotacaoCamera;
                camera.fieldOfView = fov;
                camera.aspect = aspecto;
                Entrada.Mover = mover;
                Entrada.Olhar = olhar;
                if (entrada != null) entrada.enabled = entradaAtiva;
                controle.enabled = controleAtivo;
                for (int i = 0; i < bracos.Length; i++)
                    if (bracos[i] != null) bracos[i].enabled = visibilidade[i];
            }
        }

        // ---------- Interface nas fotos ----------
        // A HUD é desenhada por cima da tela (Screen Space Overlay) e não sai numa RenderTexture.
        // Para as fotos, ela passa a ser desenhada por uma câmera só dela, no tamanho da foto, e é
        // colocada por cima do mundo com a mesma mistura de cores da tela do celular.

        private void PrepararInterface(HUD hud, Camera principal)
        {
            canvasHud = hud.GetComponentInChildren<Canvas>(true).rootCanvas;
            foreach (Transform parte in canvasHud.GetComponentsInChildren<Transform>(true))
            {
                camadasOriginais.Add((parte.gameObject, parte.gameObject.layer));
                parte.gameObject.layer = CamadaInterface;
                // A ajuda de teclado só existe no editor: não aparece no celular, então não aparece na foto.
                if (parte.name == "Ajuda editor" && parte.gameObject.activeSelf)
                {
                    ajudaEditor = parte.gameObject;
                    ajudaEditor.SetActive(false);
                }
            }
            cameraPrincipal = principal;
            mascaraOriginal = principal.cullingMask;
            principal.cullingMask &= ~(1 << CamadaInterface);

            texturaInterface = new RenderTexture(Largura, Altura, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var objeto = new GameObject("Câmera da foto (interface)");
            cameraInterface = objeto.AddComponent<Camera>();
            cameraInterface.enabled = false; // só desenha quando o fotógrafo pede
            cameraInterface.clearFlags = CameraClearFlags.SolidColor;
            cameraInterface.cullingMask = 1 << CamadaInterface;
            cameraInterface.nearClipPlane = 0.01f;
            cameraInterface.farClipPlane = 10f;
            cameraInterface.allowHDR = false;
            cameraInterface.allowMSAA = false;
            cameraInterface.targetTexture = texturaInterface; // a interface se ajusta a 2340×1080

            canvasHud.renderMode = RenderMode.ScreenSpaceCamera;
            canvasHud.worldCamera = cameraInterface;
            canvasHud.planeDistance = 1f;
        }

        private void DesfazerInterface()
        {
            if (canvasHud == null) return;
            if (cameraPrincipal != null) cameraPrincipal.cullingMask = mascaraOriginal;
            canvasHud.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasHud.worldCamera = null;
            if (ajudaEditor != null) ajudaEditor.SetActive(true);
            foreach ((GameObject objeto, int camada) in camadasOriginais)
            {
                if (objeto != null) objeto.layer = camada;
            }
            camadasOriginais.Clear();
            if (cameraInterface != null) Destroy(cameraInterface.gameObject);
            if (texturaInterface != null)
            {
                texturaInterface.Release();
                Destroy(texturaInterface);
            }
            canvasHud = null;
        }

        /// <summary>
        /// Desenha a interface duas vezes (fundo preto e fundo branco). A diferença entre as duas diz
        /// quanto cada pixel da interface cobre o mundo, para qualquer transparência:
        /// final = preto + mundo × (branco − preto), em cor linear (como a tela mistura).
        /// </summary>
        private void SobreporInterface(Texture2D foto)
        {
            Canvas.ForceUpdateCanvases();
            cameraInterface.backgroundColor = Color.black;
            Renderizar(cameraInterface, texturaInterface);
            Texture2D preto = Ler(texturaInterface);
            cameraInterface.backgroundColor = Color.white;
            Renderizar(cameraInterface, texturaInterface);
            Texture2D branco = Ler(texturaInterface);

            Color32[] mundo = foto.GetPixels32();
            Color32[] p = preto.GetPixels32();
            Color32[] b = branco.GetPixels32();
            float[] linear = TabelaLinear();
            for (int i = 0; i < mundo.Length; i++)
            {
                mundo[i] = new Color32(
                    Misturar(mundo[i].r, p[i].r, b[i].r, linear),
                    Misturar(mundo[i].g, p[i].g, b[i].g, linear),
                    Misturar(mundo[i].b, p[i].b, b[i].b, linear),
                    255);
            }
            foto.SetPixels32(mundo);
            foto.Apply();
            Destroy(preto);
            Destroy(branco);
        }

        private static byte Misturar(byte mundo, byte preto, byte branco, float[] linear)
        {
            float cobertura = Mathf.Clamp01(linear[branco] - linear[preto]); // quanto do mundo aparece
            float resultado = linear[preto] + linear[mundo] * cobertura;
            return (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Clamp01(resultado)) * 255f), 0, 255);
        }

        private static float[] tabelaLinear;

        private static float[] TabelaLinear()
        {
            if (tabelaLinear != null) return tabelaLinear;
            tabelaLinear = new float[256];
            for (int i = 0; i < 256; i++) tabelaLinear[i] = Mathf.GammaToLinearSpace(i / 255f);
            return tabelaLinear;
        }

        private static void AplicarModoHud(HUD hud, ModoFotoHUD modo)
        {
            hud.FotoLimpar();
            HUD.ModoFoto = modo;
            if (modo == ModoFotoHUD.Nenhum) return;
            hud.FotoMostrarAviso(Textos.T("aviso.sem_ar"));
            if (modo != ModoFotoHUD.Combate) return;
            hud.FotoMostrarNivel(5);
            hud.FotoMostrarAlvo(FindAnyObjectByType<Jogo.Combate.AlvoCombate>());
        }

        private Painel painelAberto = Painel.Nenhum;
        private DadosEstacao bauDaFoto;

        private void AbrirPainel(HUD hud, Painel painel, Partida partida, Jangada jangada)
        {
            if (painel == painelAberto) return;
            if (painelAberto == Painel.Bau) partida.FecharBau();
            if (painelAberto != Painel.Nenhum) hud.FecharTodosOsPaineis();
            painelAberto = painel;
            switch (painel)
            {
                case Painel.Mochila: hud.FotoAbrirMochila(); break;
                case Painel.Fabricar: hud.FotoAbrirFabricar(); break;
                case Painel.Construcao: if (!hud.ConstrucaoAberta) hud.AlternarConstrucao(); break;
                case Painel.Diario: hud.AbrirDiario(); break;
                case Painel.Configuracoes: hud.AbrirConfiguracoes(); break;
                case Painel.Bau: AbrirBauDaFoto(partida, jangada); break;
            }
        }

        /// <summary>Baú pequeno na célula livre mais perto do jogador (longe, o jogo fecharia a tela), com itens.</summary>
        private void AbrirBauDaFoto(Partida partida, Jangada jangada)
        {
            if (bauDaFoto == null)
            {
                bauDaFoto = BauDeProva.Criar(partida, jangada);
                if (bauDaFoto == null)
                {
                    Debug.LogError("[FotografoVistas] 17-bau-aberto: não achei célula livre para o baú");
                    return;
                }
            }
            partida.AbrirBau(bauDaFoto);
            Debug.Log($"[FotografoVistas] 17-bau-aberto: tela do baú aberta={(partida.BauAberto != null)}");
        }

        private bool extremoAplicado;
        private float tamanhoAntes, campoAntes;
        private bool canhotoAntes;

        private void AplicarExtremo(bool extremo)
        {
            if (extremo == extremoAplicado) return;
            extremoAplicado = extremo;
            if (extremo)
            {
                tamanhoAntes = Configuracoes.TamanhoBotoes;
                campoAntes = Configuracoes.CampoVisao;
                canhotoAntes = Configuracoes.Canhoto;
            }
            Configuracoes.TamanhoBotoes = extremo ? Configuracoes.BotoesMaximo : tamanhoAntes;
            Configuracoes.CampoVisao = extremo ? Configuracoes.CampoVisaoMaximo : campoAntes;
            Configuracoes.Canhoto = extremo || canhotoAntes;
        }

        private static void MostrarMao(Renderer[] mao, bool mostrar)
        {
            foreach (Renderer desenho in mao)
            {
                if (desenho != null) desenho.enabled = mostrar;
            }
        }

        // ---------- Renderização ----------

        private static void Renderizar(Camera camera, RenderTexture textura)
        {
            var pedido = new RenderPipeline.StandardRequest { destination = textura };
            if (RenderPipeline.SupportsRenderRequest(camera, pedido))
            {
                RenderPipeline.SubmitRenderRequest(camera, pedido);
                return;
            }
            RenderTexture antes = camera.targetTexture;
            camera.targetTexture = textura;
            camera.Render();
            camera.targetTexture = antes;
        }

        private static Texture2D Ler(RenderTexture textura)
        {
            RenderTexture antes = RenderTexture.active;
            RenderTexture.active = textura;
            var leitura = new Texture2D(Largura, Altura, TextureFormat.RGB24, false);
            leitura.ReadPixels(new Rect(0, 0, Largura, Altura), 0, 0);
            leitura.Apply();
            RenderTexture.active = antes;
            return leitura;
        }

        // ---------- Andares ----------

        private static void MostrarAndares(Jangada jangada, bool mostrar)
        {
            foreach (Transform filho in jangada.transform)
            {
                if (filho.name.StartsWith("Andar provisório")) filho.gameObject.SetActive(mostrar);
            }
        }
    }
}

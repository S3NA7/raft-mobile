using System.Collections.Generic;
using System.IO;
using Jogo.UI;
using UnityEditor;
using UnityEngine;

namespace Jogo.Ferramentas
{
    /// <summary>
    /// Gera, uma única vez, os 14 sprites 9-slice e circulares da interface nova (P6-01)
    /// em Assets/_Projeto/UI/Sprites, seguindo a paleta única de <see cref="TemaUI"/>.
    /// Funciona pelo menu do editor e em batchmode, sem diálogos e 100% determinístico.
    /// </summary>
    public static class GerarSpritesUI
    {
        private const string PastaProjeto = "Assets/_Projeto";
        private const string NomePastaUI = "UI";
        private const string NomePastaSprites = "Sprites";
        private const string CaminhoPastaUI = PastaProjeto + "/" + NomePastaUI;
        private const string CaminhoPastaSprites = CaminhoPastaUI + "/" + NomePastaSprites;

        private const float PixelsPorUnidadePadrao = 100f;

        private readonly struct SpecSprite
        {
            public readonly string NomeArquivo;
            public readonly int Largura;
            public readonly int Altura;
            public readonly Vector4 Borda9Slice; // (esquerda, baixo, direita, cima)

            public SpecSprite(string nomeArquivo, int largura, int altura, Vector4 borda9Slice)
            {
                NomeArquivo = nomeArquivo;
                Largura = largura;
                Altura = altura;
                Borda9Slice = borda9Slice;
            }
        }

        private readonly struct EstiloBotao
        {
            public readonly Color CorFace;
            public readonly Color CorFaceBase;
            public readonly Color CorRealce;
            public readonly Color CorCrista;
            public readonly Color CorBordaBaixo;
            public readonly Color CorBordaFundo;
            public readonly float ForcaVeio;
            public readonly bool EMetalico;
            public readonly uint Semente;

            public EstiloBotao(
                Color corFace,
                Color corFaceBase,
                Color corRealce,
                Color corCrista,
                Color corBordaBaixo,
                Color corBordaFundo,
                float forcaVeio,
                bool eMetalico,
                uint semente)
            {
                CorFace = corFace;
                CorFaceBase = corFaceBase;
                CorRealce = corRealce;
                CorCrista = corCrista;
                CorBordaBaixo = corBordaBaixo;
                CorBordaFundo = corBordaFundo;
                ForcaVeio = forcaVeio;
                EMetalico = eMetalico;
                Semente = semente;
            }
        }

        [MenuItem("Jogo/Gerar sprites da interface", priority = 49)]
        public static void Gerar()
        {
            GarantirPastas();

            string pastaDisco = Path.Combine(Application.dataPath, "_Projeto", NomePastaUI, NomePastaSprites);
            Directory.CreateDirectory(pastaDisco);

            List<SpecSprite> gerados = new List<SpecSprite>(14);

            // 1. Botões físicos (128x128, borda 9-slice 44 em todos os lados)
            Vector4 bordaBotao = new Vector4(44f, 44f, 44f, 44f);

            EstiloBotao estiloMadeira = new EstiloBotao(
                corFace: TemaUI.FaceBotao,
                corFaceBase: Misturar(TemaUI.FaceBotao, TemaUI.BordaBaixo, 0.24f),
                corRealce: TemaUI.RealceBotao,
                corCrista: ClarearQuente(TemaUI.RealceBotao, 0.20f),
                corBordaBaixo: TemaUI.BordaBaixo,
                corBordaFundo: Escurecer(TemaUI.BordaBaixo, 0.28f),
                forcaVeio: 0.065f,
                eMetalico: false,
                semente: 101u);
            SalvarSprite(pastaDisco, gerados, new SpecSprite("botao_madeira.png", 128, 128, bordaBotao),
                GerarBotaoFisico(128, 128, estiloMadeira));

            EstiloBotao estiloLatao = new EstiloBotao(
                corFace: TemaUI.Latao,
                corFaceBase: Misturar(TemaUI.Latao, TemaUI.LataoBorda, 0.22f),
                corRealce: ClarearQuente(TemaUI.Latao, 0.42f),
                corCrista: ClarearQuente(TemaUI.Latao, 0.62f),
                corBordaBaixo: TemaUI.LataoBorda,
                corBordaFundo: Escurecer(TemaUI.LataoBorda, 0.24f),
                forcaVeio: 0.040f,
                eMetalico: true,
                semente: 211u);
            SalvarSprite(pastaDisco, gerados, new SpecSprite("botao_latao.png", 128, 128, bordaBotao),
                GerarBotaoFisico(128, 128, estiloLatao));

            EstiloBotao estiloPerigo = new EstiloBotao(
                corFace: TemaUI.Perigo,
                corFaceBase: Misturar(TemaUI.Perigo, TemaUI.PerigoBorda, 0.24f),
                corRealce: ClarearQuente(TemaUI.Perigo, 0.30f),
                corCrista: ClarearQuente(TemaUI.Perigo, 0.48f),
                corBordaBaixo: TemaUI.PerigoBorda,
                corBordaFundo: Escurecer(TemaUI.PerigoBorda, 0.26f),
                forcaVeio: 0.048f,
                eMetalico: false,
                semente: 307u);
            SalvarSprite(pastaDisco, gerados, new SpecSprite("botao_perigo.png", 128, 128, bordaBotao),
                GerarBotaoFisico(128, 128, estiloPerigo));

            // 2. Painel de madeira escura (128x128, 92% opaco, canto ~32 px, filete interno)
            SalvarSprite(pastaDisco, gerados, new SpecSprite("painel.png", 128, 128, new Vector4(38f, 38f, 38f, 38f)),
                GerarPainel(128, 128, 409u));

            // 3. Pergaminho com bordas irregulares e manchadas (128x128, canto ~24 px)
            SalvarSprite(pastaDisco, gerados, new SpecSprite("pergaminho.png", 128, 128, new Vector4(32f, 32f, 32f, 32f)),
                GerarPergaminho(128, 128, 503u));

            // 4. Cartões de item/receita (128x128)
            Vector4 bordaCartao = new Vector4(28f, 28f, 28f, 28f);
            SalvarSprite(pastaDisco, gerados, new SpecSprite("cartao.png", 128, 128, bordaCartao),
                GerarCartao(128, 128, selecionado: false, semente: 607u));
            SalvarSprite(pastaDisco, gerados, new SpecSprite("cartao_selecionado.png", 128, 128, bordaCartao),
                GerarCartao(128, 128, selecionado: true, semente: 613u));

            // 5. Slots da barra de ferramentas (96x96, côncavos)
            Vector4 bordaSlot = new Vector4(24f, 24f, 24f, 24f);
            SalvarSprite(pastaDisco, gerados, new SpecSprite("slot.png", 96, 96, bordaSlot),
                GerarSlot(96, 96, selecionado: false, semente: 709u));
            SalvarSprite(pastaDisco, gerados, new SpecSprite("slot_selecionado.png", 96, 96, bordaSlot),
                GerarSlot(96, 96, selecionado: true, semente: 719u));

            // 6. Barras de status em cápsula (64x24)
            Vector4 bordaBarra = new Vector4(12f, 6f, 12f, 6f);
            SalvarSprite(pastaDisco, gerados, new SpecSprite("barra_trilho.png", 64, 24, bordaBarra),
                GerarBarraTrilho(64, 24));
            SalvarSprite(pastaDisco, gerados, new SpecSprite("barra_preenchimento.png", 64, 24, bordaBarra),
                GerarBarraPreenchimento(64, 24));

            // 7. Joystick virtual (base 256x256 e pino 128x128)
            SalvarSprite(pastaDisco, gerados, new SpecSprite("joystick_base.png", 256, 256, Vector4.zero),
                GerarJoystickBase(256, 256, 809u));
            SalvarSprite(pastaDisco, gerados, new SpecSprite("joystick_pino.png", 128, 128, Vector4.zero),
                GerarJoystickPino(128, 128, 907u));

            // 8. Sombra suave 9-slice (128x128, borda 48)
            SalvarSprite(pastaDisco, gerados, new SpecSprite("sombra.png", 128, 128, new Vector4(48f, 48f, 48f, 48f)),
                GerarSombra(128, 128));

            // Atualiza a base de assets uma vez e configura todos os importadores
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            for (int i = 0; i < gerados.Count; i++)
            {
                ConfigurarImportacaoSprite(gerados[i]);
            }

            Debug.Log("[GerarSpritesUI] " + gerados.Count + " sprites");
        }

        // ---------- 1. Botões físicos (madeira, latão, perigo) ----------

        private static Color32[] GerarBotaoFisico(int largura, int altura, in EstiloBotao estilo)
        {
            Color32[] pixels = new Color32[largura * altura];
            float cx = largura * 0.5f;
            float cy = altura * 0.5f;

            // Corpo externo: 124x124 com raio ~40 px (termina em 42 <= borda 44).
            float hxCorpo = cx - 2f;
            float hyCorpo = cy - 2f;
            float raioCorpo = 40f;

            // Face deslocada para cima: cria borda inferior escura de ~10 px e filete lateral/topo de ~2.5 px.
            // Raio inferior = 32 px garante que o arco da face termine em y = 12 + 32 = 44 (dentro do 9-slice).
            float hxFace = hxCorpo - 2.5f;
            float yMinFace = 12f;
            float yMaxFace = altura - 4.5f;
            float cyFace = (yMinFace + yMaxFace) * 0.5f;
            float hyFace = (yMaxFace - yMinFace) * 0.5f;
            float raioFaceTopo = 37.5f;
            float raioFaceBaixo = 32f;

            for (int y = 0; y < altura; y++)
            {
                float py = y + 0.5f;
                int linha = y * largura;
                float tVert = Mathf.Clamp01((py - yMinFace) / (yMaxFace - yMinFace));

                for (int x = 0; x < largura; x++)
                {
                    float px = x + 0.5f;

                    float sdfCorpo = SdfRetanguloArredondado(px, py, cx, cy, hxCorpo, hyCorpo, raioCorpo, raioCorpo);
                    float alfa = CoberturaSdf(sdfCorpo, 0.85f);

                    // Cor da base/lábio inferior (mais escura no fundinho para peso físico)
                    float tBase = Mathf.Clamp01(py / 28f);
                    Color corBase = Misturar(estilo.CorBordaFundo, estilo.CorBordaBaixo, Suavizar(tBase));

                    // Leve variação de veio mesmo na borda inferior (muito discreta)
                    float veioBase = VeioMadeiraHorizontal(px, py, estilo.Semente + 19u);
                    corBase = AplicarLuminosidade(corBase, (veioBase - 0.5f) * 0.03f);

                    // Avaliação da face principal
                    float sdfFace = SdfRetanguloArredondado(px, py, cx, cyFace, hxFace, hyFace, raioFaceTopo, raioFaceBaixo);
                    float mascaraFace = CoberturaSdf(sdfFace, 0.90f);

                    // Gradiente vertical suave na face (mais claro em cima, mais profundo perto da borda de baixo)
                    Color corFace = Misturar(estilo.CorFaceBase, estilo.CorFace, Mathf.Pow(tVert, 0.75f));

                    // Realce superior de ~6 px acompanhando o contorno arredondado do topo
                    float sdfRealce = SdfRetanguloArredondado(px, py + 6.0f, cx, cyFace, hxFace, hyFace, raioFaceTopo, raioFaceBaixo);
                    float mascaraRealce = SmoothStep(-2.4f, 1.4f, sdfRealce);
                    corFace = Misturar(corFace, estilo.CorRealce, mascaraRealce * 0.92f);

                    // Crista luminosa bem fina (~2 px) no topo do realce
                    float sdfCrista = SdfRetanguloArredondado(px, py + 2.2f, cx, cyFace, hxFace, hyFace, raioFaceTopo, raioFaceBaixo);
                    float mascaraCrista = SmoothStep(-1.1f, 0.7f, sdfCrista);
                    corFace = Misturar(corFace, estilo.CorCrista, mascaraCrista * 0.50f);

                    // Sombra sutil no encontro inferior da face com o lábio de baixo (~3.5 px)
                    float sdfVincoBaixo = SdfRetanguloArredondado(px, py - 3.8f, cx, cyFace, hxFace, hyFace, raioFaceTopo, raioFaceBaixo);
                    float mascaraVincoBaixo = SmoothStep(-1.6f, 1.4f, sdfVincoBaixo);
                    corFace = Misturar(corFace, estilo.CorBordaBaixo, mascaraVincoBaixo * 0.24f);

                    // Textura sutil (veio horizontal de madeira ou acetinado metálico)
                    if (estilo.EMetalico)
                    {
                        float escovado = (Fbm(px * 0.035f, py * 0.22f, estilo.Semente) - 0.5f) * 2f;
                        // Faixa suave de brilho acetinado no terço superior
                        float faixaLuz = Mathf.Exp(-Mathf.Pow((tVert - 0.74f) / 0.22f, 2f)) * 0.07f;
                        corFace = AplicarLuminosidade(corFace, escovado * estilo.ForcaVeio + faixaLuz);
                    }
                    else
                    {
                        float veio = (VeioMadeiraHorizontal(px, py, estilo.Semente) - 0.5f) * 2f;
                        // Reduz levemente o veio na zona do realce para mantê-lo limpo e legível
                        float pesoVeio = 1f - mascaraRealce * 0.45f;
                        corFace = AplicarLuminosidade(corFace, veio * estilo.ForcaVeio * pesoVeio);
                    }

                    // Vinheta muito leve nas extremidades laterais da face para sensação arredondada
                    float distLateral = Mathf.Clamp01((-sdfFace) / 9f);
                    corFace = Misturar(Misturar(corFace, estilo.CorBordaBaixo, 0.14f), corFace, Suavizar(distLateral));

                    Color final = Misturar(corBase, corFace, mascaraFace);
                    final.a = alfa;
                    pixels[linha + x] = ParaColor32(final);
                }
            }

            return pixels;
        }

        // ---------- 2. Painel de madeira escura (128x128, 92% opaco) ----------

        private static Color32[] GerarPainel(int largura, int altura, uint semente)
        {
            Color32[] pixels = new Color32[largura * altura];
            float cx = largura * 0.5f;
            float cy = altura * 0.5f;

            float hxCorpo = cx - 2f;
            float hyCorpo = cy - 2f;
            float raioCorpo = 32f;

            // Miolo ligeiramente deslocado para cima (borda escura ~3 px no topo/lados e ~5 px embaixo)
            float hxInterno = hxCorpo - 3f;
            float cyInterno = cy + 1f;
            float hyInterno = hyCorpo - 4f;
            float raioInterno = 29f;

            Color corPainelBase = Opaco(TemaUI.Painel);
            float alfaPainel = TemaUI.Painel.a; // 0.92f
            Color corPainelTopo = ClarearQuente(corPainelBase, 0.09f);
            Color corPainelFundo = Misturar(corPainelBase, TemaUI.BordaBaixo, 0.25f);
            Color corBorda = TemaUI.BordaBaixo;
            Color corFileteTopo = Misturar(TemaUI.RealceBotao, TemaUI.FaceBotao, 0.30f);
            Color corFileteBaixo = Misturar(TemaUI.FaceBotao, corPainelBase, 0.45f);

            for (int y = 0; y < altura; y++)
            {
                float py = y + 0.5f;
                int linha = y * largura;
                float tVert = Mathf.Clamp01(py / altura);

                for (int x = 0; x < largura; x++)
                {
                    float px = x + 0.5f;

                    float sdfCorpo = SdfRetanguloArredondado(px, py, cx, cy, hxCorpo, hyCorpo, raioCorpo, raioCorpo);
                    float coberturaExterna = CoberturaSdf(sdfCorpo, 0.85f);

                    float sdfInterno = SdfRetanguloArredondado(px, py, cx, cyInterno, hxInterno, hyInterno, raioInterno, raioInterno);
                    float mascaraMiolo = CoberturaSdf(sdfInterno, 0.90f);

                    // Cor do miolo com degradê vertical e veio horizontal sutil
                    Color corMiolo = Misturar(corPainelFundo, corPainelTopo, Suavizar(tVert));
                    float veio = (VeioMadeiraHorizontal(px, py, semente) - 0.5f) * 2f;
                    corMiolo = AplicarLuminosidade(corMiolo, veio * 0.042f);

                    // Filete interno levemente mais claro (entalhe fino a ~4.2 px da borda interna)
                    float distInterna = -sdfInterno;
                    float mascaraFilete = SmoothStep(2.0f, 3.3f, distInterna) * (1f - SmoothStep(4.7f, 6.2f, distInterna));
                    Color corFilete = Misturar(corFileteBaixo, corFileteTopo, Mathf.Pow(tVert, 0.7f));
                    corMiolo = Misturar(corMiolo, corFilete, mascaraFilete * 0.62f);

                    // Sombra bem sutil logo abaixo do filete superior para dar relevo de moldura
                    float sombraMoldura = SmoothStep(5.5f, 7.2f, distInterna) * (1f - SmoothStep(8.5f, 11.5f, distInterna));
                    corMiolo = Misturar(corMiolo, corBorda, sombraMoldura * 0.18f);

                    // Borda externa com leve realce de 1.5 px no extremo topo
                    Color corContorno = corBorda;
                    float sdfTopoBorda = SdfRetanguloArredondado(px, py + 2.0f, cx, cy, hxCorpo, hyCorpo, raioCorpo, raioCorpo);
                    float brilhoTopoBorda = SmoothStep(-0.8f, 0.8f, sdfTopoBorda);
                    corContorno = Misturar(corContorno, TemaUI.FaceBotao, brilhoTopoBorda * 0.28f);

                    Color cor = Misturar(corContorno, corMiolo, mascaraMiolo);
                    float alfaAlvo = Mathf.Lerp(0.96f, alfaPainel, mascaraMiolo);
                    cor.a = coberturaExterna * alfaAlvo;

                    pixels[linha + x] = ParaColor32(cor);
                }
            }

            return pixels;
        }

        // ---------- 3. Pergaminho (128x128, bordas irregulares e manchadas) ----------

        private static Color32[] GerarPergaminho(int largura, int altura, uint semente)
        {
            Color32[] pixels = new Color32[largura * altura];
            float cx = largura * 0.5f;
            float cy = altura * 0.5f;

            float hx = cx - 5f; // 59 px -> folga de 5 px para irregularidade da borda
            float hy = cy - 5f;
            float raio = 24f;

            Color corPapel = TemaUI.Pergaminho;
            Color corBorda = TemaUI.PergaminhoEscuro;
            Color corMancha = Misturar(TemaUI.PergaminhoEscuro, TemaUI.RealceBotao, 0.24f);
            Color corContorno = Misturar(TemaUI.PergaminhoEscuro, TemaUI.FaceBotao, 0.36f);

            for (int y = 0; y < altura; y++)
            {
                float py = y + 0.5f;
                int linha = y * largura;
                float tVert = Mathf.Clamp01(py / altura);

                for (int x = 0; x < largura; x++)
                {
                    float px = x + 0.5f;

                    // Atenua a irregularidade na faixa central de 9-slice para esticar limpo, mantendo cantos orgânicos
                    float pesoCantoX = SmoothStep(18f, 44f, Mathf.Abs(px - cx));
                    float pesoCantoY = SmoothStep(18f, 44f, Mathf.Abs(py - cy));
                    float pesoIrreg = 0.42f + 0.58f * Mathf.Max(pesoCantoX, pesoCantoY);

                    float ondaBorda = (Fbm(px * 0.052f, py * 0.052f, semente) - 0.5f) * 3.4f
                                    + (Fbm(px * 0.135f, py * 0.135f, semente + 29u) - 0.5f) * 1.2f;
                    float desvioBorda = ondaBorda * pesoIrreg;

                    float sdf = SdfRetanguloArredondado(px, py, cx, cy, hx, hy, raio, raio) + desvioBorda;
                    float alfa = CoberturaSdf(sdf, 0.90f);
                    float distBorda = Mathf.Max(0f, -sdf);

                    // Granulado fino e manchas bem sutis do papel
                    float granuladoFino = (RuidoValor(px * 0.65f, py * 0.65f, semente + 71u) - 0.5f) * 0.036f;
                    float manchaLarga = Fbm(px * 0.045f, py * 0.045f, semente + 113u);
                    float manchaMedia = Fbm(px * 0.11f, py * 0.11f, semente + 157u);

                    Color cor = Misturar(corPapel, ClarearQuente(corPapel, 0.10f), Suavizar(tVert) * 0.35f);
                    cor = Misturar(cor, corBorda, Mathf.Clamp01((manchaLarga - 0.46f) * 0.42f));

                    // Faixa de borda manchada (#E2CB98) com largura orgânica variável
                    float alcanceMancha = 10f + manchaMedia * 10f + pesoCantoX * pesoCantoY * 7f;
                    float fatorBorda = 1f - SmoothStep(0f, alcanceMancha, distBorda);
                    cor = Misturar(cor, corBorda, fatorBorda * 0.85f);

                    // Manchas um pouco mais escuras pontuais nos cantos e beiradas
                    float fatorManchaForte = fatorBorda * SmoothStep(0.42f, 0.78f, manchaMedia);
                    cor = Misturar(cor, corMancha, fatorManchaForte * 0.58f);

                    // Filete externo suave de acabamento (evita que o pergaminho suma contra o céu claro)
                    float contorno = 1f - SmoothStep(0.6f, 2.5f, distBorda);
                    cor = Misturar(cor, corContorno, contorno * 0.65f);

                    cor = AplicarLuminosidade(cor, granuladoFino);
                    cor.a = alfa;
                    pixels[linha + x] = ParaColor32(cor);
                }
            }

            return pixels;
        }

        // ---------- 4. Cartão normal e selecionado (128x128) ----------

        private static Color32[] GerarCartao(int largura, int altura, bool selecionado, uint semente)
        {
            Color32[] pixels = new Color32[largura * altura];
            float cx = largura * 0.5f;
            float cy = altura * 0.5f;

            float hx = cx - 2f;
            float hy = cy - 2f;
            float raio = 20f;

            Color corPapel = selecionado ? ClarearQuente(TemaUI.Pergaminho, 0.14f) : TemaUI.Pergaminho;
            Color corBordaPergaminho = TemaUI.PergaminhoEscuro;
            Color corContornoPergaminho = Misturar(TemaUI.PergaminhoEscuro, TemaUI.FaceBotao, 0.30f);
            Color corSombraInterna = Misturar(TemaUI.PergaminhoEscuro, TemaUI.RealceBotao, 0.18f);

            Color corLataoTopo = ClarearQuente(TemaUI.Latao, 0.38f);
            Color corLataoBaixo = Misturar(TemaUI.Latao, TemaUI.LataoBorda, 0.24f);

            for (int y = 0; y < altura; y++)
            {
                float py = y + 0.5f;
                int linha = y * largura;
                float tVert = Mathf.Clamp01(py / altura);

                for (int x = 0; x < largura; x++)
                {
                    float px = x + 0.5f;

                    float sdf = SdfRetanguloArredondado(px, py, cx, cy, hx, hy, raio, raio);
                    float alfa = CoberturaSdf(sdf, 0.85f);
                    float distBorda = Mathf.Max(0f, -sdf);

                    // Fundo de pergaminho com granulado leve
                    float granulado = (RuidoValor(px * 0.70f, py * 0.70f, semente) - 0.5f) * 0.028f;
                    float texturaPapel = (Fbm(px * 0.065f, py * 0.065f, semente + 37u) - 0.5f) * 0.030f;

                    Color cor = Misturar(Misturar(corPapel, corBordaPergaminho, 0.10f), corPapel, Suavizar(tVert));
                    cor = AplicarLuminosidade(cor, granulado + texturaPapel);

                    if (!selecionado)
                    {
                        // Sombra interna leve (mais marcada no topo, tipo cartão encaixado)
                        float sdfTopo = SdfRetanguloArredondado(px, py + 5.5f, cx, cy, hx, hy, raio, raio);
                        float sombraTopo = SmoothStep(-4.5f, 1.5f, sdfTopo);
                        float sombraGeral = 1f - SmoothStep(3.5f, 10.5f, distBorda);
                        cor = Misturar(cor, corSombraInterna, Mathf.Max(sombraTopo * 0.42f, sombraGeral * 0.24f));

                        // Borda fina #E2CB98 (~4 px) + extremidade levemente definida (~1.5 px)
                        float mascaraBorda = 1f - SmoothStep(3.0f, 4.6f, distBorda);
                        cor = Misturar(cor, corBordaPergaminho, mascaraBorda);

                        float mascaraContorno = 1f - SmoothStep(0.8f, 2.1f, distBorda);
                        cor = Misturar(cor, corContornoPergaminho, mascaraContorno * 0.75f);
                    }
                    else
                    {
                        // Leve reflexo dourado na beirada interna do pergaminho
                        float brilhoInterno = 1f - SmoothStep(7.0f, 14.0f, distBorda);
                        cor = Misturar(cor, TemaUI.Latao, brilhoInterno * 0.14f);

                        // Filete interno separando o latão do pergaminho
                        float fileteInterno = SmoothStep(6.8f, 7.6f, distBorda) * (1f - SmoothStep(8.2f, 9.4f, distBorda));
                        cor = Misturar(cor, TemaUI.LataoBorda, fileteInterno * 0.65f);

                        // Borda de latão de ~6 px (de 1.5 px até 7.5 px)
                        float mascaraLatao = 1f - SmoothStep(6.8f, 8.0f, distBorda);
                        Color corAro = Misturar(corLataoBaixo, corLataoTopo, Mathf.Pow(tVert, 0.75f));

                        // Realce extra no topo do aro de latão
                        float sdfRealceLatao = SdfRetanguloArredondado(px, py + 4.0f, cx, cy, hx, hy, raio, raio);
                        float realceAro = SmoothStep(-1.5f, 1.5f, sdfRealceLatao);
                        corAro = Misturar(corAro, ClarearQuente(TemaUI.Latao, 0.55f), realceAro * 0.45f);

                        cor = Misturar(cor, corAro, mascaraLatao);

                        // Contorno externo fino de latão escuro (#B87A16)
                        float contornoExt = 1f - SmoothStep(1.0f, 2.2f, distBorda);
                        cor = Misturar(cor, TemaUI.LataoBorda, contornoExt * 0.90f);
                    }

                    cor.a = alfa;
                    pixels[linha + x] = ParaColor32(cor);
                }
            }

            return pixels;
        }

        // ---------- 5. Slots da barra de ferramentas (96x96, côncavos) ----------

        private static Color32[] GerarSlot(int largura, int altura, bool selecionado, uint semente)
        {
            Color32[] pixels = new Color32[largura * altura];
            float cx = largura * 0.5f;
            float cy = altura * 0.5f;

            float hx = cx - 2f;
            float hy = cy - 2f;
            float raio = 18f;

            float espessuraAro = selecionado ? 5.8f : 3.2f;
            float hxInterno = hx - espessuraAro;
            float hyInterno = hy - espessuraAro;
            float raioInterno = Mathf.Max(6f, raio - espessuraAro);

            Color corFundoBase = selecionado
                ? Misturar(Opaco(TemaUI.Painel), TemaUI.FaceBotao, 0.22f)
                : Misturar(Opaco(TemaUI.Painel), TemaUI.BordaBaixo, 0.46f);
            Color corFundoBaixo = ClarearQuente(corFundoBase, 0.08f);
            Color corSombraTopo = Escurecer(TemaUI.BordaBaixo, 0.42f);

            Color corAroEscuro = Escurecer(TemaUI.BordaBaixo, 0.22f);
            Color corAroBaixoLuz = Misturar(TemaUI.RealceBotao, TemaUI.FaceBotao, 0.45f);

            Color corLataoTopo = ClarearQuente(TemaUI.Latao, 0.40f);
            Color corLataoBaixo = Misturar(TemaUI.Latao, TemaUI.LataoBorda, 0.24f);

            for (int y = 0; y < altura; y++)
            {
                float py = y + 0.5f;
                int linha = y * largura;
                float tVert = Mathf.Clamp01(py / altura);

                for (int x = 0; x < largura; x++)
                {
                    float px = x + 0.5f;

                    float sdfExt = SdfRetanguloArredondado(px, py, cx, cy, hx, hy, raio, raio);
                    float alfa = CoberturaSdf(sdfExt, 0.85f);
                    float distExt = Mathf.Max(0f, -sdfExt);

                    float sdfInt = SdfRetanguloArredondado(px, py, cx, cy, hxInterno, hyInterno, raioInterno, raioInterno);
                    float mascaraMiolo = CoberturaSdf(sdfInt, 0.90f);

                    // Fundo côncavo: ligeiramente mais claro embaixo e bem sombreado em cima
                    Color corMiolo = Misturar(corFundoBaixo, corFundoBase, Suavizar(tVert));
                    float veio = (VeioMadeiraHorizontal(px, py, semente) - 0.5f) * 2f;
                    corMiolo = AplicarLuminosidade(corMiolo, veio * 0.045f);

                    // Sombra interna projetada pela borda superior (efeito rebaixado/côncavo)
                    float sdfSombraTopo = SdfRetanguloArredondado(px, py + 8.5f, cx, cy, hxInterno, hyInterno, raioInterno, raioInterno);
                    float sombraTopo = SmoothStep(-4.5f, 2.2f, sdfSombraTopo);
                    float sombraLaterais = 1f - SmoothStep(0f, 6.5f, Mathf.Max(0f, -sdfInt));
                    corMiolo = Misturar(corMiolo, corSombraTopo, Mathf.Clamp01(sombraTopo * 0.62f + sombraLaterais * 0.22f));

                    // Reflexo sutil na borda interna de baixo (luz que bate no fundo da cavidade)
                    float sdfLuzBaixo = SdfRetanguloArredondado(px, py - 2.8f, cx, cy, hxInterno, hyInterno, raioInterno, raioInterno);
                    float luzBaixo = SmoothStep(-1.0f, 1.2f, sdfLuzBaixo);
                    corMiolo = Misturar(corMiolo, selecionado ? TemaUI.Latao : TemaUI.FaceBotao, luzBaixo * 0.20f);

                    Color corAro;
                    if (!selecionado)
                    {
                        // Borda externa do slot: escura em cima e sutilmente iluminada na quina inferior (côncavo)
                        float sdfQuinaBaixo = SdfRetanguloArredondado(px, py - 3.0f, cx, cy, hx, hy, raio, raio);
                        float quinaBaixo = SmoothStep(-1.0f, 1.2f, sdfQuinaBaixo);
                        corAro = Misturar(corAroEscuro, corAroBaixoLuz, quinaBaixo * 0.55f);
                    }
                    else
                    {
                        corAro = Misturar(corLataoBaixo, corLataoTopo, Mathf.Pow(tVert, 0.72f));
                        float contornoExt = 1f - SmoothStep(0.9f, 2.0f, distExt);
                        corAro = Misturar(corAro, TemaUI.LataoBorda, contornoExt * 0.90f);

                        // Filete interno fino entre o latão e o miolo
                        float fileteInt = 1f - SmoothStep(0.0f, 1.6f, sdfInt);
                        corAro = Misturar(corAro, TemaUI.LataoBorda, fileteInt * 0.58f);
                    }

                    Color cor = Misturar(corAro, corMiolo, mascaraMiolo);
                    cor.a = alfa;
                    pixels[linha + x] = ParaColor32(cor);
                }
            }

            return pixels;
        }

        // ---------- 6. Barras de status em cápsula (64x24) ----------

        private static Color32[] GerarBarraTrilho(int largura, int altura)
        {
            Color32[] pixels = new Color32[largura * altura];
            float cx = largura * 0.5f;
            float cy = altura * 0.5f;
            float hx = cx - 1f;
            float hy = cy - 1f;
            float raio = hy; // 11 px -> cápsula perfeita dentro de border (12, 6, 12, 6)

            Color corBase = Opaco(TemaUI.BarraTrilho);
            float alfaBase = TemaUI.BarraTrilho.a; // 0.70f
            Color corSombraTopo = Escurecer(corBase, 0.50f);
            Color corBordaBaixo = Misturar(corBase, TemaUI.FaceBotao, 0.34f);

            for (int y = 0; y < altura; y++)
            {
                float py = y + 0.5f;
                int linha = y * largura;

                for (int x = 0; x < largura; x++)
                {
                    float px = x + 0.5f;

                    float sdf = SdfRetanguloArredondado(px, py, cx, cy, hx, hy, raio, raio);
                    float cobertura = CoberturaSdf(sdf, 0.75f);

                    // Sombra interna no topo para sensação de canaleta funda
                    float sdfTopo = SdfRetanguloArredondado(px, py + 4.2f, cx, cy, hx, hy, raio, raio);
                    float sombraTopo = SmoothStep(-2.2f, 1.2f, sdfTopo);

                    // Filete bem discreto embaixo
                    float sdfBaixo = SdfRetanguloArredondado(px, py - 1.8f, cx, cy, hx, hy, raio, raio);
                    float fileteBaixo = SmoothStep(-0.6f, 0.9f, sdfBaixo);

                    Color cor = Misturar(corBase, corSombraTopo, sombraTopo * 0.65f);
                    cor = Misturar(cor, corBordaBaixo, fileteBaixo * 0.40f);

                    float alfaAlvo = Mathf.Lerp(alfaBase, Mathf.Min(0.84f, alfaBase + 0.12f), sombraTopo);
                    cor.a = cobertura * alfaAlvo;

                    pixels[linha + x] = ParaColor32(cor);
                }
            }

            return pixels;
        }

        private static Color32[] GerarBarraPreenchimento(int largura, int altura)
        {
            Color32[] pixels = new Color32[largura * altura];
            float cx = largura * 0.5f;
            float cy = altura * 0.5f;
            float hx = cx - 1f;
            float hy = cy - 1f;
            float raio = hy; // 11 px -> cápsula perfeita dentro de border (12, 6, 12, 6)

            for (int y = 0; y < altura; y++)
            {
                float py = y + 0.5f;
                int linha = y * largura;
                float tVert = Mathf.Clamp01((py - 1f) / (altura - 2f));

                for (int x = 0; x < largura; x++)
                {
                    float px = x + 0.5f;

                    float sdf = SdfRetanguloArredondado(px, py, cx, cy, hx, hy, raio, raio);
                    float alfa = CoberturaSdf(sdf, 0.75f);

                    // Escala de cinza/branco puro para tingir com as cores de TemaUI sem sujar o matiz
                    float brilho = Mathf.Lerp(0.82f, 0.96f, Suavizar(tVert));

                    // Realce superior suave acompanhando a cápsula
                    float sdfRealce = SdfRetanguloArredondado(px, py + 4.8f, cx, cy, hx, hy, raio, raio);
                    float mascaraRealce = SmoothStep(-1.8f, 1.2f, sdfRealce);
                    brilho = Mathf.Lerp(brilho, 1.0f, mascaraRealce);

                    // Sombra bem leve na base da cápsula para volume cilíndrico
                    float sdfBaixo = SdfRetanguloArredondado(px, py - 2.6f, cx, cy, hx, hy, raio, raio);
                    float sombraBaixo = SmoothStep(-1.2f, 1.0f, sdfBaixo);
                    brilho = Mathf.Lerp(brilho, 0.74f, sombraBaixo * 0.55f);

                    Color cor = new Color(brilho, brilho, brilho, alfa);
                    pixels[linha + x] = ParaColor32(cor);
                }
            }

            return pixels;
        }

        // ---------- 7. Joystick virtual (base 256x256 e pino 128x128) ----------

        private static Color32[] GerarJoystickBase(int largura, int altura, uint semente)
        {
            Color32[] pixels = new Color32[largura * altura];
            float cx = largura * 0.5f;
            float cy = altura * 0.5f;

            const float RaioExternoBase = 115f;
            const float EspessuraAnel = 18f;
            const float RaioInternoBase = RaioExternoBase - EspessuraAnel;

            Color corAnelBase = Misturar(Opaco(TemaUI.Painel), TemaUI.FaceBotao, 0.42f);
            Color corAnelTopo = TemaUI.RealceBotao;
            Color corAnelBaixo = TemaUI.BordaBaixo;
            Color corMiolo = Opaco(TemaUI.BarraTrilho);

            for (int y = 0; y < altura; y++)
            {
                float py = y + 0.5f;
                int linha = y * largura;

                for (int x = 0; x < largura; x++)
                {
                    float px = x + 0.5f;
                    float dx = px - cx;
                    float dy = py - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float angulo = Mathf.Atan2(dy, dx);

                    // Leve irregularidade artesanal no contorno do aro (quebra o círculo vetorial duro)
                    float irreg = (Mathf.Sin(angulo * 3f + 0.7f) * 0.55f
                                + Mathf.Cos(angulo * 5f - 1.2f) * 0.35f
                                + (Fbm(px * 0.045f, py * 0.045f, semente) - 0.5f) * 1.4f);

                    float raioExt = RaioExternoBase + irreg;
                    float raioInt = RaioInternoBase + irreg * 0.75f;

                    float sdfExt = dist - raioExt;
                    float coberturaExt = CoberturaSdf(sdfExt, 1.0f);

                    // Máscara do anel de madeira (entre raioInt e raioExt)
                    float sdfInt = raioInt - dist; // < 0 fora do miolo (no anel), > 0 dentro do miolo
                    float mascaraMiolo = CoberturaSdf(-sdfInt, 1.0f);

                    // Iluminação do anel de madeira: luz de cima + abaulamento radial + veio sutil
                    float tVertAnel = Mathf.Clamp01(0.5f + (dy / RaioExternoBase) * 0.5f);
                    float tRadial = Mathf.Clamp01((dist - raioInt) / EspessuraAnel);
                    float abaulamento = Mathf.Sin(tRadial * Mathf.PI);

                    Color corAnel = Misturar(corAnelBaixo, corAnelBase, 0.35f + 0.65f * Suavizar(tVertAnel));
                    corAnel = Misturar(corAnel, corAnelTopo, abaulamento * Mathf.Pow(tVertAnel, 1.25f) * 0.68f);

                    float veio = (VeioMadeiraHorizontal(px, py, semente + 23u) - 0.5f) * 2f;
                    corAnel = AplicarLuminosidade(corAnel, veio * 0.055f);

                    // Contornos sutis nas bordas externa e interna do aro
                    float bordaExtAro = SmoothStep(0.82f, 1.0f, tRadial);
                    float bordaIntAro = 1f - SmoothStep(0.0f, 0.16f, tRadial);
                    corAnel = Misturar(corAnel, corAnelBaixo, Mathf.Max(bordaExtAro * 0.72f, bordaIntAro * 0.58f));

                    // 4 pequenas marcas entalhadas nos pontos cardeais (N, S, L, O)
                    float alinhamentoCardeal = Mathf.Max(Mathf.Abs(Mathf.Cos(angulo)), Mathf.Abs(Mathf.Sin(angulo)));
                    float marcaAng = SmoothStep(0.992f, 0.9985f, alinhamentoCardeal);
                    float marcaRad = SmoothStep(0.22f, 0.34f, tRadial) * (1f - SmoothStep(0.66f, 0.78f, tRadial));
                    float marca = marcaAng * marcaRad;
                    corAnel = Misturar(corAnel, corAnelTopo, marca * 0.35f);

                    // Miolo translúcido discreto (mais escuro junto ao aro, mais transparente no centro)
                    float tMiolo = Mathf.Clamp01(dist / RaioInternoBase);
                    float alfaMiolo = Mathf.Lerp(0.14f, 0.28f, tMiolo * tMiolo);

                    // Pequeno anel central de referência bem sutil
                    float anelCentro = Mathf.Exp(-Mathf.Pow((dist - 24f) / 2.2f, 2f));
                    Color corDentro = Misturar(corMiolo, TemaUI.RealceBotao, anelCentro * 0.45f);
                    alfaMiolo = Mathf.Clamp01(alfaMiolo + anelCentro * 0.12f);

                    float alfaAnel = Mathf.Lerp(0.76f, 0.84f, bordaExtAro);

                    Color cor = Misturar(corAnel, corDentro, mascaraMiolo);
                    float alfaAlvo = Mathf.Lerp(alfaAnel, alfaMiolo, mascaraMiolo);
                    cor.a = coberturaExt * alfaAlvo;

                    pixels[linha + x] = ParaColor32(cor);
                }
            }

            return pixels;
        }

        private static Color32[] GerarJoystickPino(int largura, int altura, uint semente)
        {
            Color32[] pixels = new Color32[largura * altura];
            float cx = largura * 0.5f;
            float cy = altura * 0.5f;

            // Sombra de contato discreta logo abaixo do pino
            float cySombra = cy - 5.5f;
            const float RaioSombra = 53f;

            // Base escura física (deslocada para baixo) e face redonda de madeira (deslocada para cima)
            float cyBase = cy - 1.5f;
            const float RaioBase = 51f;

            float cyFace = cy + 2.5f;
            const float RaioFace = 47.5f;

            Color corFaceBase = Misturar(TemaUI.FaceBotao, TemaUI.BordaBaixo, 0.24f);
            Color corCrista = ClarearQuente(TemaUI.RealceBotao, 0.24f);
            Color corBordaFundo = Escurecer(TemaUI.BordaBaixo, 0.28f);

            for (int y = 0; y < altura; y++)
            {
                float py = y + 0.5f;
                int linha = y * largura;

                for (int x = 0; x < largura; x++)
                {
                    float px = x + 0.5f;

                    float dxBase = px - cx;
                    float dyBase = py - cyBase;
                    float distBase = Mathf.Sqrt(dxBase * dxBase + dyBase * dyBase);
                    float angulo = Mathf.Atan2(dyBase, dxBase);

                    // Irregularidade artesanal muito suave
                    float irreg = (Mathf.Sin(angulo * 3f + 1.1f) * 0.45f
                                + Mathf.Cos(angulo * 5f - 0.6f) * 0.25f);

                    // Sombra suave embaixo do pino
                    float distSombra = Mathf.Sqrt(dxBase * dxBase + (py - cySombra) * (py - cySombra));
                    float alfaSombra = 0.24f * (1f - SmoothStep(RaioSombra - 11f, RaioSombra + 3f, distSombra));

                    // Corpo/base escura do botão redondo
                    float sdfBase = distBase - (RaioBase + irreg);
                    float coberturaBase = CoberturaSdf(sdfBase, 0.90f);
                    float tBase = Mathf.Clamp01((py - (cyBase - RaioBase)) / (RaioBase * 0.65f));
                    Color corBase = Misturar(corBordaFundo, TemaUI.BordaBaixo, Suavizar(tBase));

                    // Face superior de madeira
                    float dxFace = px - cx;
                    float dyFace = py - cyFace;
                    float distFace = Mathf.Sqrt(dxFace * dxFace + dyFace * dyFace);
                    float sdfFace = distFace - (RaioFace + irreg * 0.85f);
                    float mascaraFace = CoberturaSdf(sdfFace, 0.95f);

                    float tVertFace = Mathf.Clamp01(0.5f + dyFace / (RaioFace * 2f));
                    Color corFace = Misturar(corFaceBase, TemaUI.FaceBotao, Mathf.Pow(tVertFace, 0.72f));

                    // Luz radial suave deslocada para cima (sensação de madeira abaulada)
                    float distLuz = Mathf.Sqrt(dxFace * dxFace + (py - (cyFace + 15f)) * (py - (cyFace + 15f)));
                    float brilhoDifuso = 1f - SmoothStep(0f, 38f, distLuz);
                    corFace = Misturar(corFace, TemaUI.RealceBotao, brilhoDifuso * 0.36f);

                    // Realce crescente no topo (~6 px) via círculo deslocado para baixo
                    float distRealce = Mathf.Sqrt(dxFace * dxFace + (py + 7.0f - cyFace) * (py + 7.0f - cyFace));
                    float mascaraRealce = SmoothStep(RaioFace + 0.5f, RaioFace + 3.8f, distRealce);
                    corFace = Misturar(corFace, TemaUI.RealceBotao, mascaraRealce * 0.92f);

                    float distCrista = Mathf.Sqrt(dxFace * dxFace + (py + 3.0f - cyFace) * (py + 3.0f - cyFace));
                    float mascaraCrista = SmoothStep(RaioFace + 0.4f, RaioFace + 2.2f, distCrista);
                    corFace = Misturar(corFace, corCrista, mascaraCrista * 0.52f);

                    // Anel torneado discreto (como um botão/tampa de madeira trabalhada)
                    float sulcoTorneado = Mathf.Exp(-Mathf.Pow((distFace - 33f) / 1.9f, 2f));
                    corFace = Misturar(corFace, TemaUI.BordaBaixo, sulcoTorneado * 0.24f);
                    float brilhoTorneado = Mathf.Exp(-Mathf.Pow((distFace - 30.8f) / 1.7f, 2f)) * Mathf.Clamp01(tVertFace * 1.1f);
                    corFace = Misturar(corFace, TemaUI.RealceBotao, brilhoTorneado * 0.22f);

                    // Veio horizontal sutil
                    float veio = (VeioMadeiraHorizontal(px, py, semente) - 0.5f) * 2f;
                    corFace = AplicarLuminosidade(corFace, veio * 0.060f * (1f - mascaraRealce * 0.45f));

                    Color corBotao = Misturar(corBase, corFace, mascaraFace);

                    // Composição limpa do botão sobre a sombra de contato (evita halo preto fora do botão)
                    float alfaFinal = coberturaBase + alfaSombra * (1f - coberturaBase);
                    Color corFinal;
                    if (coberturaBase > 0.001f)
                    {
                        float pesoBotao = coberturaBase / Mathf.Max(0.0001f, alfaFinal);
                        corFinal = Misturar(Color.black, corBotao, pesoBotao);
                    }
                    else
                    {
                        corFinal = alfaSombra > 0.001f ? Color.black : corBotao;
                    }

                    corFinal.a = alfaFinal;
                    pixels[linha + x] = ParaColor32(corFinal);
                }
            }

            return pixels;
        }

        // ---------- 8. Sombra suave borrada 9-slice (128x128, borda 48) ----------

        private static Color32[] GerarSombra(int largura, int altura)
        {
            Color32[] pixels = new Color32[largura * altura];
            float cx = largura * 0.5f;
            float cy = altura * 0.5f;

            // Núcleo interno: hx=30, hy=30, raio=14 -> centro dos arcos em 64 ± 16 = 48 e 80 (exato no 9-slice 48!).
            // Queda de blur de 32 px zera totalmente a 2 px da borda da imagem.
            const float HxNucleo = 30f;
            const float HyNucleo = 30f;
            const float RaioNucleo = 14f;
            const float RaioBlur = 32f;
            float alfaMaximo = TemaUI.Sombra.a; // 0.35f

            for (int y = 0; y < altura; y++)
            {
                float py = y + 0.5f;
                int linha = y * largura;

                for (int x = 0; x < largura; x++)
                {
                    float px = x + 0.5f;
                    float sdf = SdfRetanguloArredondado(px, py, cx, cy, HxNucleo, HyNucleo, RaioNucleo, RaioNucleo);

                    float alfa;
                    if (sdf <= 0f)
                    {
                        alfa = alfaMaximo;
                    }
                    else if (sdf >= RaioBlur)
                    {
                        alfa = 0f;
                    }
                    else
                    {
                        float perfil = Suavizar(1f - sdf / RaioBlur);
                        alfa = alfaMaximo * perfil * perfil;
                    }

                    pixels[linha + x] = ParaColor32(new Color(0f, 0f, 0f, alfa));
                }
            }

            return pixels;
        }

        // ---------- Salvamento e configuração do importador ----------

        private static void GarantirPastas()
        {
            if (!AssetDatabase.IsValidFolder(CaminhoPastaUI))
            {
                AssetDatabase.CreateFolder(PastaProjeto, NomePastaUI);
            }

            if (!AssetDatabase.IsValidFolder(CaminhoPastaSprites))
            {
                AssetDatabase.CreateFolder(CaminhoPastaUI, NomePastaSprites);
            }
        }

        private static void SalvarSprite(string pastaDisco, List<SpecSprite> lista, SpecSprite spec, Color32[] pixels)
        {
            string caminhoDisco = Path.Combine(pastaDisco, spec.NomeArquivo);
            Texture2D textura = new Texture2D(spec.Largura, spec.Altura, TextureFormat.RGBA32, mipChain: false, linear: false);
            try
            {
                textura.SetPixels32(pixels);
                textura.Apply(updateMipmaps: false, makeNoLongerReadable: false);
                byte[] bytesPng = textura.EncodeToPNG();
                File.WriteAllBytes(caminhoDisco, bytesPng);
            }
            finally
            {
                Object.DestroyImmediate(textura);
            }

            lista.Add(spec);
        }

        private static void ConfigurarImportacaoSprite(SpecSprite spec)
        {
            string caminhoAsset = CaminhoPastaSprites + "/" + spec.NomeArquivo;
            TextureImporter importador = AssetImporter.GetAtPath(caminhoAsset) as TextureImporter;
            if (importador == null)
            {
                AssetDatabase.ImportAsset(caminhoAsset, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                importador = AssetImporter.GetAtPath(caminhoAsset) as TextureImporter;
            }

            if (importador == null)
            {
                Debug.LogError("[GerarSpritesUI] Não consegui abrir o importador de " + caminhoAsset);
                return;
            }

            int tamanhoMax = Mathf.NextPowerOfTwo(Mathf.Max(spec.Largura, spec.Altura));

            importador.textureType = TextureImporterType.Sprite;
            importador.spriteImportMode = SpriteImportMode.Single;
            importador.spritePixelsPerUnit = PixelsPorUnidadePadrao;
            importador.spriteBorder = spec.Borda9Slice;

            TextureImporterSettings configs = new TextureImporterSettings();
            importador.ReadTextureSettings(configs);
            configs.spriteMeshType = SpriteMeshType.FullRect;
            configs.spriteExtrude = 1;
            configs.spriteGenerateFallbackPhysicsShape = false;
            importador.SetTextureSettings(configs);

            importador.sRGBTexture = true;
            importador.alphaSource = TextureImporterAlphaSource.FromInput;
            importador.alphaIsTransparency = true;
            importador.mipmapEnabled = false;
            importador.filterMode = FilterMode.Bilinear;
            importador.wrapMode = TextureWrapMode.Clamp;
            importador.npotScale = TextureImporterNPOTScale.None;
            importador.maxTextureSize = tamanhoMax;
            importador.textureCompression = TextureImporterCompression.Uncompressed;

            // Android: RGBA32 sem perda (todos os 14 sprites juntos ocupam < 1 MB e evitam banding/blocos no 9-slice)
            TextureImporterPlatformSettings android = importador.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = tamanhoMax;
            android.format = TextureImporterFormat.RGBA32;
            android.textureCompression = TextureImporterCompression.Uncompressed;
            importador.SetPlatformTextureSettings(android);

            importador.SaveAndReimport();
        }

        // ---------- Geometria (SDF), cores e ruído determinístico ----------

        /// <summary>
        /// Distância com sinal para retângulo arredondado permitindo raios distintos no topo e na base.
        /// Negativo dentro da forma, 0 na borda, positivo fora.
        /// </summary>
        private static float SdfRetanguloArredondado(
            float px, float py,
            float cx, float cy,
            float hx, float hy,
            float raioTopo, float raioBaixo)
        {
            float raio = py >= cy ? raioTopo : raioBaixo;
            float qx = Mathf.Abs(px - cx) - (hx - raio);
            float qy = Mathf.Abs(py - cy) - (hy - raio);
            float foraX = Mathf.Max(qx, 0f);
            float foraY = Mathf.Max(qy, 0f);
            float fora = Mathf.Sqrt(foraX * foraX + foraY * foraY);
            float dentro = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return fora + dentro - raio;
        }

        private static float CoberturaSdf(float sdf, float meiaLarguraAA)
        {
            return 1f - SmoothStep(-meiaLarguraAA, meiaLarguraAA, sdf);
        }

        private static float SmoothStep(float borda0, float borda1, float x)
        {
            float t = Mathf.Clamp01((x - borda0) / (borda1 - borda0));
            return t * t * (3f - 2f * t);
        }

        private static float Suavizar(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        /// <summary>
        /// Veio de madeira suave predominantemente horizontal (estica sem distorcer no 9-slice).
        /// </summary>
        private static float VeioMadeiraHorizontal(float px, float py, uint semente)
        {
            float onda = (Fbm(px * 0.018f, py * 0.055f, semente + 13u) - 0.5f) * 6.5f;
            float yFluxo = py + onda;
            float fibras = 0.5f + 0.5f * Mathf.Sin(yFluxo * 0.42f + semente * 0.13f);
            float ruidoLongo = Fbm(px * 0.024f, yFluxo * 0.16f, semente);
            return Mathf.Clamp01(fibras * 0.42f + ruidoLongo * 0.58f);
        }

        private static float Fbm(float x, float y, uint semente)
        {
            float soma = 0f;
            float amp = 0.55f;
            float freq = 1f;
            float norm = 0f;

            for (int o = 0; o < 3; o++)
            {
                soma += RuidoValor(x * freq, y * freq, semente + (uint)(o * 97)) * amp;
                norm += amp;
                amp *= 0.48f;
                freq *= 2.03f;
            }

            return soma / norm;
        }

        private static float RuidoValor(float x, float y, uint semente)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = Suavizar(x - x0);
            float fy = Suavizar(y - y0);

            float v00 = Hash01(x0, y0, semente);
            float v10 = Hash01(x0 + 1, y0, semente);
            float v01 = Hash01(x0, y0 + 1, semente);
            float v11 = Hash01(x0 + 1, y0 + 1, semente);

            float vx0 = Mathf.Lerp(v00, v10, fx);
            float vx1 = Mathf.Lerp(v01, v11, fx);
            return Mathf.Lerp(vx0, vx1, fy);
        }

        private static float Hash01(int x, int y, uint semente)
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + semente * 1442695041u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0x00FFFFFFu) / 16777216f;
        }

        private static Color Opaco(Color cor)
        {
            return new Color(cor.r, cor.g, cor.b, 1f);
        }

        private static Color Misturar(Color a, Color b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Color(
                a.r + (b.r - a.r) * t,
                a.g + (b.g - a.g) * t,
                a.b + (b.b - a.b) * t,
                a.a + (b.a - a.a) * t);
        }

        private static Color ClarearQuente(Color cor, float forca)
        {
            // Puxa para um creme quente (#FFF5DC) em vez de branco frio, mantendo o visual cartoon.
            Color luzQuente = new Color(1f, 0.96f, 0.86f, cor.a);
            return Misturar(cor, luzQuente, forca);
        }

        private static Color Escurecer(Color cor, float forca)
        {
            float fator = 1f - Mathf.Clamp01(forca);
            return new Color(cor.r * fator, cor.g * fator, cor.b * fator, cor.a);
        }

        private static Color AplicarLuminosidade(Color cor, float delta)
        {
            if (delta >= 0f)
            {
                return ClarearQuente(cor, delta);
            }

            return Escurecer(cor, -delta);
        }

        private static Color32 ParaColor32(Color cor)
        {
            return new Color32(
                (byte)Mathf.RoundToInt(Mathf.Clamp01(cor.r) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(cor.g) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(cor.b) * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(cor.a) * 255f));
        }
    }
}

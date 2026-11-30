using System.Collections.Generic;
using System.Diagnostics;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Interacao;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>
    /// Testes do visual da construção 3D (V1-02): combinador por setor 4×4×andar, pintura por cor de vértice,
    /// fábrica de modelos/caixas simples e porta articulada.
    /// </summary>
    public class CombinadorConstrucao3DTestes
    {
        private GameObject raiz;
        private CombinadorConstrucao3D combinador;
        private readonly List<GameObject> extras = new List<GameObject>();

        [SetUp]
        public void Preparar()
        {
            raiz = new GameObject("JangadaTeste3D");
            combinador = raiz.AddComponent<CombinadorConstrucao3D>();
            combinador.UsarCaixasSimples = true;
        }

        [TearDown]
        public void Limpar()
        {
            if (combinador != null) combinador.LimparTudo();
            if (raiz != null) Object.DestroyImmediate(raiz);
            for (int i = 0; i < extras.Count; i++)
            {
                if (extras[i] != null) Object.DestroyImmediate(extras[i]);
            }
            extras.Clear();
            raiz = null;
            combinador = null;
        }

        [Test]
        public void SetorDe_CentradoNaJangada_EOTelhadoDoTopoFicaNoUltimoAndar()
        {
            int Coluna(int x) => CombinadorConstrucao3D.SetorDe(TiposPeca.Piso, x, 1, 0, 0).x;
            foreach (int x in new[] { -6, -5, -4, -3 }) Assert.AreEqual(-1, Coluna(x), "célula " + x);
            foreach (int x in new[] { -2, -1, 0, 1 }) Assert.AreEqual(0, Coluna(x), "célula " + x);
            foreach (int x in new[] { 2, 3, 4, 5 }) Assert.AreEqual(1, Coluna(x), "célula " + x);
            // Paredes de fora: a do lado negativo é guardada na célula −7, mas fica na divisa −6.
            Assert.AreEqual(-1, CombinadorConstrucao3D.SetorDe(TiposPeca.Parede, -7, 0, 0, 1).x);
            Assert.AreEqual(1, CombinadorConstrucao3D.SetorDe(TiposPeca.Parede, 5, 0, 0, 1).x);
            Assert.AreEqual(-1, CombinadorConstrucao3D.SetorDe(TiposPeca.Parede, 0, 0, -7, 0).z);
            Assert.AreEqual(2, CombinadorConstrucao3D.SetorDe(TiposPeca.Piso, 0, 2, 0, 0).y);
            Assert.AreEqual(2, CombinadorConstrucao3D.SetorDe(TiposPeca.Telhado, 0, 3, 0, 0).y);

            combinador.Registrar(Peca(1, TiposPeca.Pilar, -1, 0, -1, lado: 2));
            combinador.Registrar(Peca(2, TiposPeca.Pilar, 0, 0, 0, lado: 2));   // mesmo setor do meio
            combinador.Registrar(Peca(3, TiposPeca.Piso, -6, 1, 0));
            combinador.Registrar(Peca(4, TiposPeca.Piso, 5, 2, 0));
            combinador.Registrar(Peca(5, TiposPeca.Telhado, 5, 3, 0));          // junto do piso do 2º andar
            combinador.RefazerAgora();
            Assert.AreEqual(3, combinador.Setores);
        }

        /// <summary>
        /// A meta de 120 chamadas vale com a jangada em qualquer lugar da grade, com as paredes de fora dos dois lados e
        /// os dois materiais das peças de verdade (madeira e corda).
        /// </summary>
        [Test]
        public void JangadaCheia_EmQualquerPosicao_FicaDentroDe120Chamadas()
        {
            int pior = 0;
            for (int ix = -11; ix <= 0; ix++)
            for (int iz = -11; iz <= 0; iz++)
            {
                var setores = new HashSet<Vector3Int>();
                for (int andar = 0; andar < MedidasJangada.MaximoAndares; andar++)
                    for (int i = 0; i < MedidasJangada.MaximoLado; i++)
                    {
                        for (int j = 0; j < MedidasJangada.MaximoLado; j++)
                        {
                            setores.Add(CombinadorConstrucao3D.SetorDe(TiposPeca.Piso, ix + i, andar, iz + j, 0));
                            setores.Add(CombinadorConstrucao3D.SetorDe(TiposPeca.Telhado, ix + i, 3, iz + j, 0));
                        }
                        setores.Add(CombinadorConstrucao3D.SetorDe(TiposPeca.Parede, ix - 1, andar, iz + i, 1));
                        setores.Add(CombinadorConstrucao3D.SetorDe(TiposPeca.Parede, ix + 11, andar, iz + i, 1));
                        setores.Add(CombinadorConstrucao3D.SetorDe(TiposPeca.Parede, ix + i, andar, iz - 1, 0));
                        setores.Add(CombinadorConstrucao3D.SetorDe(TiposPeca.Parede, ix + i, andar, iz + 11, 0));
                    }
                if (ix == -6 && iz == -6) Assert.AreEqual(27, setores.Count, "jangada centrada: 3 × 3 colunas e 3 andares");
                pior = Mathf.Max(pior, setores.Count);
            }
            TestContext.WriteLine($"jangada 12×12×3: 54 chamadas centrada, {pior * 2} na pior posição (2 materiais)");
            Assert.LessOrEqual(pior * 2, 120);
        }

        [Test]
        public void SomaDosVertices_BateComASomaDasPecas()
        {
            int vPilar = ContarVerticesCaixa(TiposPeca.Pilar);
            int vParede = ContarVerticesCaixa(TiposPeca.Parede);
            int vJanela = ContarVerticesCaixa(TiposPeca.Janela);
            int vEscada = ContarVerticesCaixa(TiposPeca.Escada);
            int vPortaBatente = ContarVerticesCaixaSemFolha(TiposPeca.Porta);

            Assert.Greater(vPilar, 0);
            Assert.Greater(vJanela, vParede);
            Assert.Greater(vPortaBatente, 0);

            combinador.Registrar(Peca(1, TiposPeca.Pilar, 0, 0, 0, lado: 2));
            combinador.Registrar(Peca(2, TiposPeca.Parede, 0, 0, 0, lado: 0));
            combinador.Registrar(Peca(3, TiposPeca.Janela, 1, 0, 0, lado: 0));
            combinador.Registrar(Peca(4, TiposPeca.Escada, 0, 0, 1, giro: 0));
            combinador.Registrar(Peca(5, TiposPeca.Porta, 5, 0, 0, lado: 0));
            combinador.RefazerAgora();

            int esperado = vPilar + vParede + vJanela + vEscada + vPortaBatente;
            Assert.AreEqual(esperado, combinador.ContarVerticesAtivos());
        }

        [Test]
        public void RemoverPeca_TiraSoOsVerticesDela_ESetorVazioDesligaRenderer()
        {
            int vPilar = ContarVerticesCaixa(TiposPeca.Pilar);
            int vParede = ContarVerticesCaixa(TiposPeca.Parede);
            int vJanela = ContarVerticesCaixa(TiposPeca.Janela);

            combinador.Registrar(Peca(10, TiposPeca.Pilar, 0, 0, 0, lado: 2));
            combinador.Registrar(Peca(11, TiposPeca.Parede, 0, 0, 0, lado: 0));
            combinador.Registrar(Peca(12, TiposPeca.Janela, 1, 0, 0, lado: 0));
            combinador.RefazerAgora();
            Assert.AreEqual(vPilar + vParede + vJanela, combinador.ContarVerticesAtivos());

            combinador.Remover(11);
            combinador.RefazerAgora();
            Assert.AreEqual(vPilar + vJanela, combinador.ContarVerticesAtivos());
            Assert.AreEqual(1, combinador.Setores);

            combinador.Remover(10);
            combinador.Remover(12);
            combinador.RefazerAgora();

            Assert.AreEqual(0, combinador.ContarVerticesAtivos());
            Assert.AreEqual(0, combinador.Setores);
            Assert.AreEqual(0, combinador.Chamadas);
            Assert.AreEqual(0, combinador.Triangulos);

            MeshRenderer[] renderers = raiz.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Assert.IsFalse(renderers[i].enabled, "Setor vazio precisa desligar o MeshRenderer.");
            }
        }

        [Test]
        public void RepintarPeca_MudaSoAsCoresDaquelaPeca_EReaproveitaMesh()
        {
            int vA = ContarVerticesCaixa(TiposPeca.Parede);
            int vB = ContarVerticesCaixa(TiposPeca.Janela);

            PecaConstruida pecaA = Peca(1, TiposPeca.Parede, 0, 0, 0, lado: 0);
            PecaConstruida pecaB = Peca(2, TiposPeca.Janela, 1, 0, 0, lado: 0);
            combinador.Registrar(pecaA);
            combinador.Registrar(pecaB);
            combinador.RefazerAgora();

            var malhas = new List<Mesh>();
            combinador.ColetarMalhasAtivas(malhas);
            Assert.AreEqual(1, malhas.Count);
            Mesh malhaAntes = malhas[0];

            Color32 branco = new Color32(255, 255, 255, 255);
            Color32[] coresAntes = malhaAntes.colors32;
            Assert.AreEqual(vA + vB, coresAntes.Length);
            for (int i = 0; i < coresAntes.Length; i++) Assert.AreEqual(branco, coresAntes[i]);

            pecaB.cor = 4; // verde-mar
            combinador.Repintar(pecaB.id);
            combinador.RefazerAgora();

            combinador.ColetarMalhasAtivas(malhas);
            Assert.AreEqual(1, malhas.Count);
            Assert.AreSame(malhaAntes, malhas[0], "A Mesh do setor deve ser reaproveitada ao refazer.");

            Color32 corEsperadaB = PaletaPintura.CorParaVertice(4);
            Assert.AreNotEqual(branco, corEsperadaB);

            Color32[] coresDepois = malhas[0].colors32;
            Assert.AreEqual(vA + vB, coresDepois.Length);
            for (int i = 0; i < vA; i++)
            {
                Assert.AreEqual(branco, coresDepois[i], "Peça não repintada não pode mudar de cor.");
            }
            for (int i = vA; i < vA + vB; i++)
            {
                Assert.AreEqual(corEsperadaB, coresDepois[i], "Peça repintada precisa receber a nova cor.");
            }
        }

        [Test]
        public void ProcessarProximoSetorSujo_RefazNoMaximoUmSetorPorQuadro()
        {
            combinador.Registrar(Peca(1, TiposPeca.Parede, 0, 0, 0));
            combinador.Registrar(Peca(2, TiposPeca.Parede, 4, 0, 0));
            combinador.Registrar(Peca(3, TiposPeca.Piso, 0, 1, 0));

            Assert.AreEqual(0, combinador.Setores);
            Assert.AreEqual(3, combinador.SetoresSujos);

            Assert.IsTrue(combinador.ProcessarProximoSetorSujo());
            Assert.AreEqual(1, combinador.Setores);
            Assert.AreEqual(2, combinador.SetoresSujos);

            Assert.IsTrue(combinador.ProcessarProximoSetorSujo());
            Assert.AreEqual(2, combinador.Setores);
            Assert.AreEqual(1, combinador.SetoresSujos);

            Assert.IsTrue(combinador.ProcessarProximoSetorSujo());
            Assert.AreEqual(3, combinador.Setores);
            Assert.AreEqual(0, combinador.SetoresSujos);

            Assert.IsFalse(combinador.ProcessarProximoSetorSujo());
            Assert.AreEqual(3, combinador.Setores);
        }

        [Test]
        public void LimparTudo_NaoDeixaMeshViva()
        {
            combinador.Registrar(Peca(1, TiposPeca.Parede, 0, 0, 0));
            combinador.Registrar(Peca(2, TiposPeca.Piso, 4, 1, 4));
            combinador.Registrar(Peca(3, TiposPeca.Telhado, -1, 2, -1));
            combinador.RefazerAgora();

            var malhas = new List<Mesh>();
            combinador.ColetarMalhasAtivas(malhas);
            Assert.AreEqual(3, malhas.Count);

            combinador.LimparTudo();

            for (int i = 0; i < malhas.Count; i++)
            {
                Assert.IsTrue(malhas[i] == null, "LimparTudo precisa destruir todas as Mesh criadas.");
            }
            Assert.AreEqual(0, raiz.GetComponentsInChildren<MeshFilter>(true).Length);
            Assert.AreEqual(0, combinador.Setores);
            Assert.AreEqual(0, combinador.Chamadas);
            Assert.AreEqual(0, combinador.Triangulos);
        }

        [Test]
        public void Casa12x12x3_ComCaixasSimples_DentroDe120Chamadas_EMedeTempoDoSetorMaisCheio()
        {
            int proximoId = 1;
            var contagemPorSetor = new Dictionary<Vector3Int, int>();
            var amostraPorSetor = new Dictionary<Vector3Int, int>();

            void Adicionar(string tipo, int x, int andar, int z, int lado = 0, int giro = 0, int cor = 0)
            {
                PecaConstruida p = Peca(proximoId++, tipo, x, andar, z, lado, giro, cor);
                combinador.Registrar(p);
                Vector3Int s = CombinadorConstrucao3D.SetorDe(tipo, x, andar, z, lado);
                contagemPorSetor.TryGetValue(s, out int atual);
                contagemPorSetor[s] = atual + 1;
                amostraPorSetor[s] = p.id;
            }

            // Casa completa de 12×12 células (0..11) × 3 andares (0, 1, 2) + telhado no nível 3.
            for (int andar = 0; andar < MedidasJangada.MaximoAndares; andar++)
            {
                for (int x = 0; x < MedidasJangada.MaximoLado; x++)
                {
                    for (int z = 0; z < MedidasJangada.MaximoLado; z++)
                    {
                        // Piso nos andares 1 e 2 (deixa o vão da escada em (1,1)).
                        if (andar > 0 && !(x == 1 && z == 1))
                        {
                            Adicionar(TiposPeca.Piso, x, andar, z, cor: andar % PaletaPintura.Quantidade);
                        }

                        // Contorno externo + divisórias internas a cada 4 células.
                        if (z == 11 || z == 3 || z == 7)
                        {
                            string tipoZ = z == 11 && x == 5 && andar == 0 ? TiposPeca.Porta
                                : (x % 3 == 0 ? TiposPeca.Janela : TiposPeca.Parede);
                            Adicionar(tipoZ, x, andar, z, lado: 0, cor: (x + andar) % PaletaPintura.Quantidade);
                        }
                        if (x == 11 || x == 3 || x == 7)
                        {
                            string tipoX = z % 3 == 0 ? TiposPeca.Janela : TiposPeca.Parede;
                            Adicionar(tipoX, x, andar, z, lado: 1, cor: (z + andar) % PaletaPintura.Quantidade);
                        }

                        // Pilares estruturais a cada 2 células.
                        if ((x & 1) == 0 && (z & 1) == 0)
                        {
                            Adicionar(TiposPeca.Pilar, x, andar, z, lado: 2);
                        }
                    }
                }

                // Escada ligando andar 0->1 e 1->2.
                if (andar < MedidasJangada.MaximoAndares - 1)
                {
                    Adicionar(TiposPeca.Escada, 1, andar, 1, giro: 0);
                }
            }

            // Telhado no nível 3 cobrindo toda a casa 12×12 (meio reto, bordas inclinadas).
            for (int x = 0; x < MedidasJangada.MaximoLado; x++)
            {
                for (int z = 0; z < MedidasJangada.MaximoLado; z++)
                {
                    bool borda = x == 0 || x == 11 || z == 0 || z == 11;
                    Adicionar(borda ? TiposPeca.TelhadoInclinado : TiposPeca.Telhado, x, 3, z, giro: x % 4, cor: 5);
                }
            }

            combinador.RefazerAgora();

            Assert.LessOrEqual(combinador.Chamadas, 120,
                $"Casa 12×12×3 passou de 120 chamadas ({combinador.Chamadas}).");
            Assert.Greater(combinador.Triangulos, 0);

            // Confere que todas as malhas têm bounds válidos.
            var malhas = new List<Mesh>();
            combinador.ColetarMalhasAtivas(malhas);
            Assert.AreEqual(combinador.Chamadas, malhas.Count);
            for (int i = 0; i < malhas.Count; i++)
            {
                Assert.Greater(malhas[i].bounds.size.sqrMagnitude, 0f);
            }

            // Mede o tempo de refazer o setor mais cheio.
            Vector3Int setorMaisCheio = default;
            int maxPecas = -1;
            foreach (KeyValuePair<Vector3Int, int> par in contagemPorSetor)
            {
                if (par.Value > maxPecas)
                {
                    maxPecas = par.Value;
                    setorMaisCheio = par.Key;
                }
            }

            int idNoSetor = amostraPorSetor[setorMaisCheio];
            // 1 aquecimento para estabilizar capacidades das listas reaproveitadas.
            combinador.Repintar(idNoSetor);
            combinador.ProcessarProximoSetorSujo();

            const int rodadas = 10;
            var cronometro = Stopwatch.StartNew();
            for (int i = 0; i < rodadas; i++)
            {
                combinador.Repintar(idNoSetor);
                combinador.ProcessarProximoSetorSujo();
            }
            cronometro.Stop();
            double tempoMedioMs = cronometro.Elapsed.TotalMilliseconds / rodadas;

            TestContext.WriteLine(
                $"Casa 12x12x3 (caixas simples): pecas={proximoId - 1}, setores={combinador.Setores}, " +
                $"chamadas={combinador.Chamadas}, triangulos={combinador.Triangulos}, " +
                $"setorMaisCheio={setorMaisCheio} ({maxPecas} pecas), tempoRefazerSetorMaisCheio={tempoMedioMs:F3} ms");
        }

        [Test]
        public void PaletaPintura_CoresEIdTinta_ConformeContrato()
        {
            Assert.AreEqual(8, PaletaPintura.Quantidade);
            Assert.AreEqual(new Color32(255, 255, 255, 255), PaletaPintura.Cor(0));
            Assert.AreEqual(new Color32(255, 255, 255, 255), PaletaPintura.CorParaVertice(0));
            Assert.IsNull(PaletaPintura.IdTinta(0));
            Assert.IsNull(PaletaPintura.IdTinta(-1));
            Assert.IsNull(PaletaPintura.IdTinta(PaletaPintura.Quantidade));

            var vistas = new HashSet<Color32> { PaletaPintura.Cor(0) };
            for (int i = 1; i < PaletaPintura.Quantidade; i++)
            {
                Assert.AreEqual("tinta", PaletaPintura.IdTinta(i));
                Color32 cor = PaletaPintura.Cor(i);
                Assert.AreEqual(255, cor.a);
                Assert.IsTrue(vistas.Add(cor), $"Cor {i} repetida na paleta.");
            }
        }

        [Test]
        public void PortaConstruida_PoseInicial_Animacao0A100Em035s_EInteragivel()
        {
            GameObject folha = FabricaConstrucao.CriarFolhaPorta(raiz.transform);
            extras.Add(folha);
            PortaConstruida porta = folha.AddComponent<PortaConstruida>();
            Collider colisor = folha.GetComponentInChildren<Collider>(true);
            Assert.IsNotNull(colisor);

            PecaConstruida dados = Peca(99, TiposPeca.Porta, 0, 0, 0, lado: 0);
            dados.aberta = false;

            int chamadas = 0;
            porta.Configurar(dados, p =>
            {
                chamadas++;
                p.aberta = !p.aberta;
                porta.AtualizarEstado();
            });

            // Começa fechada, sem animar, e já interagível pelo RegistroInteracao.
            Assert.AreEqual(0f, porta.AnguloAtual, 1e-3f);
            Assert.IsFalse(porta.enabled);
            Assert.IsTrue(RegistroInteracao.Tentar(colisor, out IInteragivel alvo));
            Assert.AreSame(porta, alvo);

            var contexto = new ContextoInteracao(null, null);
            Assert.IsTrue(porta.PodeInteragir(in contexto));
            Assert.AreEqual(Textos.T("porta.abrir"), porta.Rotulo(in contexto));

            // Interagir alterna a peça e dispara animação de 0° a 100° em 0,35 s.
            Assert.AreEqual(ResultadoInteracao.Concluida, porta.Interagir(in contexto));
            Assert.AreEqual(1, chamadas);
            Assert.IsTrue(dados.aberta);
            Assert.IsTrue(porta.enabled);

            porta.AvancarAnimacao(PortaConstruida.DuracaoAnimacao * 0.5f);
            Assert.AreEqual(50f, porta.AnguloAtual, 0.5f);
            Assert.IsTrue(porta.enabled);

            porta.AvancarAnimacao(PortaConstruida.DuracaoAnimacao * 0.5f);
            Assert.AreEqual(100f, porta.AnguloAtual, 1e-3f);
            Assert.IsFalse(porta.enabled, "Precisa desligar Update ao terminar o giro.");
            Assert.IsTrue(porta.PodeInteragir(in contexto), "Desligar Update não pode impedir novas interações.");
            Assert.AreEqual(Textos.T("porta.fechar"), porta.Rotulo(in contexto));

            // Configurar já aberta começa na pose 100° sem animar.
            porta.Configurar(dados, null);
            Assert.AreEqual(100f, porta.AnguloAtual, 1e-3f);
            Assert.IsFalse(porta.enabled);

            // No modo de teste o Unity não chama o OnDestroy sozinho.
            typeof(PortaConstruida).GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(porta, null);
            Assert.IsFalse(RegistroInteracao.Tentar(colisor, out _));
            Object.DestroyImmediate(folha);
        }

        private static PecaConstruida Peca(int id, string tipo, int x, int andar, int z,
            int lado = 0, int giro = 0, int cor = 0)
        {
            return new PecaConstruida(tipo, x, andar, z, lado, giro)
            {
                id = id,
                cor = cor,
            };
        }

        private static int ContarVerticesCaixa(string tipo)
        {
            GameObject temp = FabricaConstrucao.CriarCaixasSimples(tipo, null);
            int total = 0;
            try
            {
                MeshFilter[] filtros = temp.GetComponentsInChildren<MeshFilter>(true);
                for (int i = 0; i < filtros.Length; i++)
                {
                    if (filtros[i].sharedMesh != null) total += filtros[i].sharedMesh.vertexCount;
                }
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
            return total;
        }

        private static int ContarVerticesCaixaSemFolha(string tipo)
        {
            GameObject temp = FabricaConstrucao.CriarCaixasSimples(tipo, null);
            int total = 0;
            try
            {
                MeshFilter[] filtros = temp.GetComponentsInChildren<MeshFilter>(true);
                for (int i = 0; i < filtros.Length; i++)
                {
                    Transform t = filtros[i].transform;
                    bool ehFolha = false;
                    while (t != null && t != temp.transform)
                    {
                        if (t.name.StartsWith("Folha")) { ehFolha = true; break; }
                        t = t.parent;
                    }
                    if (!ehFolha && filtros[i].sharedMesh != null) total += filtros[i].sharedMesh.vertexCount;
                }
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
            return total;
        }
    }
}

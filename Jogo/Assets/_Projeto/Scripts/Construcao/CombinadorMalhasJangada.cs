using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Construcao
{
    /// <summary>
    /// P9-02: combina por material as malhas estáticas da jangada (fundações, flutuadores, paredes e pilares)
    /// em malhas filhas no espaço local da jangada, reduzindo as chamadas de desenho sem prejudicar o recorte
    /// da câmera e do passe de sombra.
    ///
    /// - Os objetos originais continuam intactos (colisores, PecaJangada, dano, reparo, construção e save);
    ///   somente os MeshRenderers combinados são desligados (o que também desliga a projeção de sombra deles).
    /// - Estações não são registradas aqui e ficam separadas.
    /// - Divide a grade em blocos espaciais pequenos de 4×4 células por andar/altura (centrados na origem,
    ///   então a jangada inicial 2×2 fica em 1 bloco e a 10×10 de estresse em 3×3 = 9 blocos por andar),
    ///   mantendo o frustum culling da câmera e do passe de sombra e cabendo em índices UInt16.
    /// - Recombina apenas os blocos sujos, no máximo 1 bloco por quadro, com prioridade para blocos que
    ///   tiveram peça removida ou destacada (sem nunca desenhar em dobro).
    /// - Zero alocação por quadro quando nada muda.
    /// - Peças que usam MaterialPropertyBlock (ex.: piscando ao levar dano) ou marcadas como destacadas
    ///   ficam fora da combinação enquanto piscam, mantendo seus MeshRenderers originais ligados.
    /// - Tudo fica no espaço local da jangada, compatível com a OrigemFlutuante.
    /// </summary>
    [DefaultExecutionOrder(90)]
    public class CombinadorMalhasJangada : MonoBehaviour
    {
        private const int TamanhoBloco = 4;
        private const int DeslocamentoBloco = TamanhoBloco / 2; // [-2..+1] no bloco (0, andar, 0)
        private const float AlturaAndar = 2.5f;
        private const float FolgaBaseAndar = AlturaAndar * 0.5f; // y em [-1,25..+1,25) cai no andar 0 (inclui flutuadores submersos)
        private const int LimiteVerticesUInt16 = 65535;

        private readonly struct ChaveGrupo : IEquatable<ChaveGrupo>
        {
            public readonly Material material;
            public readonly ShadowCastingMode sombras;
            public readonly bool recebeSombras;
            public readonly int camada;
            public readonly bool temCores;
            public readonly bool temTangentes;

            public ChaveGrupo(Material material, ShadowCastingMode sombras, bool recebeSombras,
                int camada, bool temCores, bool temTangentes)
            {
                this.material = material;
                this.sombras = sombras;
                this.recebeSombras = recebeSombras;
                this.camada = camada;
                this.temCores = temCores;
                this.temTangentes = temTangentes;
            }

            public bool Equals(ChaveGrupo outro)
            {
                return material == outro.material
                    && sombras == outro.sombras
                    && recebeSombras == outro.recebeSombras
                    && camada == outro.camada
                    && temCores == outro.temCores
                    && temTangentes == outro.temTangentes;
            }

            public override bool Equals(object obj) => obj is ChaveGrupo outro && Equals(outro);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = material != null ? material.GetInstanceID() : 0;
                    h = (h * 397) ^ (int)sombras;
                    h = (h * 397) ^ (recebeSombras ? 1 : 0);
                    h = (h * 397) ^ camada;
                    h = (h * 397) ^ (temCores ? 2 : 0);
                    h = (h * 397) ^ (temTangentes ? 4 : 0);
                    return h;
                }
            }
        }

        private sealed class PecaRegistrada
        {
            public GameObject raiz;
            public Vector3Int bloco;
            public bool destacada;
            public readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
            public readonly List<MeshFilter> filtros = new List<MeshFilter>();
            public readonly List<bool> controlado = new List<bool>();
            public readonly List<bool> combinadoAtualmente = new List<bool>();
        }

        private sealed class LoteCombinado
        {
            public GameObject objeto;
            public MeshFilter filtro;
            public MeshRenderer renderer;
            public Mesh malha;
        }

        private sealed class Bloco
        {
            public Vector3Int coordenada;
            public bool sujo;
            public bool urgente;
            public bool temLoteAtivo;
            public readonly List<PecaRegistrada> pecas = new List<PecaRegistrada>();
            public readonly List<LoteCombinado> lotes = new List<LoteCombinado>();
        }

        private sealed class AcumuladorGrupo
        {
            public readonly List<CombineInstance> instancias = new List<CombineInstance>();
            public int totalVertices;
        }

        private readonly Dictionary<Vector3Int, Bloco> blocos = new Dictionary<Vector3Int, Bloco>();
        private readonly Dictionary<GameObject, PecaRegistrada> pecasPorObjeto = new Dictionary<GameObject, PecaRegistrada>();
        private readonly List<Bloco> blocosSujos = new List<Bloco>();
        private readonly Dictionary<ChaveGrupo, AcumuladorGrupo> gruposTemp = new Dictionary<ChaveGrupo, AcumuladorGrupo>();
        private readonly Stack<AcumuladorGrupo> poolGrupos = new Stack<AcumuladorGrupo>();
        private readonly List<MeshRenderer> bufferRenderers = new List<MeshRenderer>();
        private readonly List<Material> bufferMateriais = new List<Material>();
        private readonly HashSet<Mesh> malhasAvisadas = new HashSet<Mesh>();

        private Transform conteiner;
        private bool temBlocoSujo;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || JOGO_TESTE
        private bool logDiagnosticoEmitido;
        private bool aguardandoLogDiagnostico;
        private int quadrosEstaveisLog;
#endif

        public int TamanhoBlocoCelulas => TamanhoBloco;
        public int QuantidadeChunksAtivos { get; private set; }
        public int QuantidadeMalhasCombinadas { get; private set; }
        public int QuantidadeRenderersCombinados { get; private set; }
        public int QuantidadeRenderersFora { get; private set; }

        /// <summary>
        /// Registra uma peça estática (fundação+flutuadores, parede, pilar) para entrar na combinação,
        /// calculando automaticamente o andar pela altura local da peça na jangada.
        /// </summary>
        public void RegistrarPeca(GameObject raiz, Vector2Int celula)
        {
            if (raiz == null) return;
            RegistrarPeca(raiz, celula, CalcularAndar(raiz.transform));
        }

        /// <summary>Registra uma peça estática em uma célula e andar específicos.</summary>
        public void RegistrarPeca(GameObject raiz, Vector2Int celula, int andar)
        {
            if (raiz == null) return;
            if (pecasPorObjeto.ContainsKey(raiz)) RemoverPecaInterno(raiz, restaurarRenderers: true);

            Vector3Int coordBloco = ChaveBloco(celula, andar);
            if (!blocos.TryGetValue(coordBloco, out Bloco bloco))
            {
                bloco = new Bloco { coordenada = coordBloco };
                blocos[coordBloco] = bloco;
            }

            var peca = new PecaRegistrada
            {
                raiz = raiz,
                bloco = coordBloco,
                destacada = false,
            };

            bufferRenderers.Clear();
            raiz.GetComponentsInChildren(true, bufferRenderers);
            for (int i = 0; i < bufferRenderers.Count; i++)
            {
                MeshRenderer mr = bufferRenderers[i];
                if (mr == null) continue;
                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null) continue;
                peca.renderers.Add(mr);
                peca.filtros.Add(mf);
                // Só gerenciamos renderers que nasceram ligados; renderers desligados de propósito permanecem intocados.
                peca.controlado.Add(mr.enabled);
                peca.combinadoAtualmente.Add(false);
            }
            bufferRenderers.Clear();

            bloco.pecas.Add(peca);
            pecasPorObjeto[raiz] = peca;
            MarcarBlocoSujo(bloco, urgente: false);
        }

        /// <summary>Remove uma peça registrada (ex.: destruída pelo tubarão) e agenda recombinação do bloco.</summary>
        public void RemoverPeca(GameObject raiz)
        {
            RemoverPecaInterno(raiz, restaurarRenderers: false);
        }

        private void RemoverPecaInterno(GameObject raiz, bool restaurarRenderers)
        {
            if (raiz == null || !pecasPorObjeto.TryGetValue(raiz, out PecaRegistrada peca)) return;
            pecasPorObjeto.Remove(raiz);

            bool estavaCombinada = false;
            for (int i = 0; i < peca.renderers.Count; i++)
            {
                if (!peca.controlado[i]) continue;
                if (peca.combinadoAtualmente[i]) estavaCombinada = true;
                peca.combinadoAtualmente[i] = false;
                MeshRenderer mr = peca.renderers[i];
                if (mr != null)
                {
                    // Ao destruir, desliga imediatamente para não piscar 1 quadro antes do Destroy().
                    // Ao re-registrar, restaura para preservar o estado original antes da nova coleta.
                    mr.enabled = restaurarRenderers;
                }
            }

            if (blocos.TryGetValue(peca.bloco, out Bloco bloco))
            {
                bloco.pecas.Remove(peca);
                MarcarBlocoSujo(bloco, urgente: estavaCombinada && bloco.temLoteAtivo);
            }
        }

        /// <summary>
        /// Exclui temporariamente uma peça da malha combinada (ex.: enquanto pisca com MaterialPropertyBlock ao levar dano)
        /// e a reinclui quando terminar.
        /// </summary>
        public void DefinirPecaDestacada(GameObject raiz, bool destacada)
        {
            if (raiz == null || !pecasPorObjeto.TryGetValue(raiz, out PecaRegistrada peca)) return;
            if (peca.destacada == destacada) return;
            peca.destacada = destacada;

            bool urgente = false;
            if (destacada)
            {
                urgente = AlgumRendererCombinado(peca);
                RestaurarRenderersPeca(peca);
            }

            if (blocos.TryGetValue(peca.bloco, out Bloco bloco))
            {
                MarcarBlocoSujo(bloco, urgente: urgente && bloco.temLoteAtivo);
            }
        }

        /// <summary>
        /// Verifica se algum MeshRenderer da peça passou a usar ou deixou de usar MaterialPropertyBlock
        /// e agenda recombinação apenas do bloco afetado.
        /// </summary>
        public void NotificarMudancaVisualPeca(GameObject raiz)
        {
            if (raiz == null || !pecasPorObjeto.TryGetValue(raiz, out PecaRegistrada peca)) return;

            bool precisaRecombinar = false;
            bool urgente = false;
            for (int i = 0; i < peca.renderers.Count; i++)
            {
                if (!peca.controlado[i]) continue;
                MeshRenderer mr = peca.renderers[i];
                if (mr == null) continue;
                bool temBloco = mr.HasPropertyBlock();
                if (temBloco && peca.combinadoAtualmente[i])
                {
                    mr.enabled = true;
                    peca.combinadoAtualmente[i] = false;
                    precisaRecombinar = true;
                    urgente = true;
                }
                else if (!temBloco && !peca.combinadoAtualmente[i] && !peca.destacada)
                {
                    precisaRecombinar = true;
                }
            }

            if (precisaRecombinar && blocos.TryGetValue(peca.bloco, out Bloco bloco))
            {
                MarcarBlocoSujo(bloco, urgente: urgente && bloco.temLoteAtivo);
            }
        }

        /// <summary>Descarta o registro de todas as peças (usado quando a jangada é totalmente reconstruída).</summary>
        public void LimparTudo()
        {
            foreach (Bloco bloco in blocos.Values)
            {
                for (int i = 0; i < bloco.lotes.Count; i++)
                {
                    LimparLote(bloco.lotes[i]);
                }
                bloco.pecas.Clear();
                bloco.sujo = false;
                bloco.urgente = false;
                bloco.temLoteAtivo = false;
            }
            pecasPorObjeto.Clear();
            blocosSujos.Clear();
            temBlocoSujo = false;
            QuantidadeChunksAtivos = 0;
            QuantidadeMalhasCombinadas = 0;
            QuantidadeRenderersCombinados = 0;
            QuantidadeRenderersFora = 0;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || JOGO_TESTE
            if (!logDiagnosticoEmitido)
            {
                aguardandoLogDiagnostico = false;
                quadrosEstaveisLog = 0;
            }
#endif
        }

        private void OnEnable()
        {
            if (conteiner != null) conteiner.gameObject.SetActive(true);
            foreach (Bloco bloco in blocos.Values)
            {
                // Mantém lotes escondidos até cada bloco recombinar (1 por quadro) para evitar desenho em dobro.
                if (bloco.temLoteAtivo) SuspenderLotesBloco(bloco);
                if (bloco.pecas.Count > 0) MarcarBlocoSujo(bloco, urgente: false);
            }
        }

        private void OnDisable()
        {
            foreach (Bloco bloco in blocos.Values)
            {
                SuspenderLotesBloco(bloco);
            }
            if (conteiner != null) conteiner.gameObject.SetActive(false);
            AtualizarEstatisticas();
        }

        private void OnDestroy()
        {
            foreach (Bloco bloco in blocos.Values)
            {
                for (int i = 0; i < bloco.lotes.Count; i++)
                {
                    LoteCombinado lote = bloco.lotes[i];
                    if (lote.malha != null) Destroy(lote.malha);
                    lote.malha = null;
                }
            }
            blocos.Clear();
            pecasPorObjeto.Clear();
            blocosSujos.Clear();
            temBlocoSujo = false;
        }

        private void LateUpdate()
        {
            if (!temBlocoSujo)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || JOGO_TESTE
                if (aguardandoLogDiagnostico) VerificarLogDiagnostico();
#endif
                return;
            }
            RecombinarProximoSujo();
        }

        private void MarcarBlocoSujo(Bloco bloco, bool urgente)
        {
            if (urgente) bloco.urgente = true;
            if (!bloco.sujo)
            {
                bloco.sujo = true;
                blocosSujos.Add(bloco);
            }
            temBlocoSujo = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || JOGO_TESTE
            if (!logDiagnosticoEmitido)
            {
                aguardandoLogDiagnostico = true;
                quadrosEstaveisLog = 0;
            }
#endif
        }

        private void RecombinarProximoSujo()
        {
            if (blocosSujos.Count == 0)
            {
                temBlocoSujo = false;
                return;
            }

            GarantirConteiner();

            // Recombina no máximo 1 bloco por quadro, priorizando blocos urgentes (remoção ou destaque)
            // para evitar picos de CPU em jangadas grandes e eliminar qualquer desenho em dobro.
            int indiceEscolhido = 0;
            for (int i = 0; i < blocosSujos.Count; i++)
            {
                if (blocosSujos[i].urgente)
                {
                    indiceEscolhido = i;
                    break;
                }
            }

            Bloco escolhido = blocosSujos[indiceEscolhido];
            int ultimo = blocosSujos.Count - 1;
            blocosSujos[indiceEscolhido] = blocosSujos[ultimo];
            blocosSujos.RemoveAt(ultimo);

            if (escolhido.sujo)
            {
                RecombinarBloco(escolhido);
            }

            // Se outro bloco urgente ficou para o próximo quadro (caso raro de 2+ blocos com destaque/remoção
            // simultâneos), desliga temporariamente seus lotes antigos e mostra só os originais remanescentes.
            for (int i = 0; i < blocosSujos.Count; i++)
            {
                Bloco pendente = blocosSujos[i];
                if (pendente.urgente && pendente.temLoteAtivo)
                {
                    SuspenderLotesBloco(pendente);
                }
            }

            temBlocoSujo = blocosSujos.Count > 0;
            AtualizarEstatisticas();
        }

        private void GarantirConteiner()
        {
            if (conteiner != null) return;
            var objeto = new GameObject("MalhasCombinadas");
            conteiner = objeto.transform;
            conteiner.SetParent(transform, false);
            conteiner.localPosition = Vector3.zero;
            conteiner.localRotation = Quaternion.identity;
            conteiner.localScale = Vector3.one;
        }

        private void RecombinarBloco(Bloco bloco)
        {
            bloco.sujo = false;
            bloco.urgente = false;
            DevolverGruposTemp();

            // Calcula o centro geométrico local do bloco para centralizar o pivô e os vértices de cada lote.
            Vector3 minPos = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 maxPos = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            bool temPosicao = false;

            for (int p = bloco.pecas.Count - 1; p >= 0; p--)
            {
                PecaRegistrada peca = bloco.pecas[p];
                if (peca.raiz == null)
                {
                    if (!ReferenceEquals(peca.raiz, null)) pecasPorObjeto.Remove(peca.raiz);
                    bloco.pecas.RemoveAt(p);
                    continue;
                }

                if (peca.destacada || !peca.raiz.activeInHierarchy) continue;

                Vector3 posLocal = PosicaoNoEspacoLocal(peca.raiz.transform, transform);
                minPos = Vector3.Min(minPos, posLocal);
                maxPos = Vector3.Max(maxPos, posLocal);
                temPosicao = true;
            }

            Vector3 centroBloco = temPosicao ? (minPos + maxPos) * 0.5f : Vector3.zero;
            Matrix4x4 paraPivoBloco = Matrix4x4.Translate(-centroBloco);

            for (int p = bloco.pecas.Count - 1; p >= 0; p--)
            {
                PecaRegistrada peca = bloco.pecas[p];
                if (peca.raiz == null)
                {
                    if (!ReferenceEquals(peca.raiz, null)) pecasPorObjeto.Remove(peca.raiz);
                    bloco.pecas.RemoveAt(p);
                    continue;
                }

                if (peca.destacada || !peca.raiz.activeInHierarchy)
                {
                    RestaurarRenderersPeca(peca);
                    continue;
                }

                for (int i = 0; i < peca.renderers.Count; i++)
                {
                    if (!peca.controlado[i]) continue;
                    MeshRenderer mr = peca.renderers[i];
                    MeshFilter mf = peca.filtros[i];
                    if (mr == null || mf == null) continue;

                    if (!TentarAdicionarRenderer(mr, mf, paraPivoBloco))
                    {
                        mr.enabled = true;
                        peca.combinadoAtualmente[i] = false;
                        continue;
                    }

                    mr.enabled = false;
                    peca.combinadoAtualmente[i] = true;
                }
            }

            int indiceLote = 0;
            foreach (KeyValuePair<ChaveGrupo, AcumuladorGrupo> par in gruposTemp)
            {
                AcumuladorGrupo grupo = par.Value;
                if (grupo.instancias.Count == 0) continue;

                var malha = new Mesh
                {
                    name = $"Jangada_{bloco.coordenada.x}_{bloco.coordenada.y}_{bloco.coordenada.z}_{par.Key.material.name}",
                    indexFormat = grupo.totalVertices >= LimiteVerticesUInt16 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                };
                malha.CombineMeshes(grupo.instancias.ToArray(), true, true, false);
                if (malha.vertexCount == 0)
                {
                    Destroy(malha);
                    continue;
                }
                // Recalcula o AABB exato dos vértices deste bloco antes de liberar os dados na CPU.
                malha.RecalculateBounds();
                malha.UploadMeshData(true);

                LoteCombinado lote = ObterOuCriarLote(bloco, indiceLote);
                lote.filtro.sharedMesh = null;
                if (lote.malha != null)
                {
                    Destroy(lote.malha);
                    lote.malha = null;
                }

                Transform tLote = lote.objeto.transform;
                tLote.localPosition = centroBloco;
                tLote.localRotation = Quaternion.identity;
                tLote.localScale = Vector3.one;

                lote.malha = malha;
                lote.filtro.sharedMesh = malha;
                lote.renderer.sharedMaterial = par.Key.material;
                lote.renderer.shadowCastingMode = par.Key.sombras;
                lote.renderer.receiveShadows = par.Key.recebeSombras;
                lote.objeto.layer = par.Key.camada;
                lote.objeto.SetActive(true);
                indiceLote++;
            }

            for (int i = indiceLote; i < bloco.lotes.Count; i++)
            {
                LimparLote(bloco.lotes[i]);
            }

            bloco.temLoteAtivo = indiceLote > 0;
            DevolverGruposTemp();
        }

        private bool TentarAdicionarRenderer(MeshRenderer mr, MeshFilter mf, Matrix4x4 paraPivoBloco)
        {
            if (!mr.gameObject.activeInHierarchy) return false;
            if (mr.HasPropertyBlock()) return false;

            Mesh malha = mf.sharedMesh;
            if (malha == null || malha.vertexCount == 0 || malha.subMeshCount == 0) return false;

            if (!malha.isReadable)
            {
                if (malhasAvisadas.Add(malha))
                {
                    Debug.LogWarning($"[CombinadorMalhasJangada] Malha '{malha.name}' sem Read/Write (isReadable=false): " +
                                     "ficou fora da combinação. Rode Jogo > Preparar malhas da jangada.");
                }
                return false;
            }

            Matrix4x4 matrizLocal = MatrizNoEspacoLocal(mf.transform, transform);
            // Escala espelhada (determinante negativo) inverteria a orientação das faces no CombineMeshes.
            if (matrizLocal.determinant < 0f) return false;

            bufferMateriais.Clear();
            mr.GetSharedMaterials(bufferMateriais);
            if (bufferMateriais.Count < malha.subMeshCount) return false;

            for (int s = 0; s < malha.subMeshCount; s++)
            {
                if (bufferMateriais[s] == null) return false;
            }

            Matrix4x4 matrizNoLote = paraPivoBloco * matrizLocal;
            bool temCores = malha.HasVertexAttribute(VertexAttribute.Color);
            bool temTangentes = malha.HasVertexAttribute(VertexAttribute.Tangent);
            ShadowCastingMode sombras = mr.shadowCastingMode;
            bool recebeSombras = mr.receiveShadows;
            int camada = mr.gameObject.layer;
            int vertices = malha.vertexCount;

            for (int s = 0; s < malha.subMeshCount; s++)
            {
                var chave = new ChaveGrupo(bufferMateriais[s], sombras, recebeSombras, camada, temCores, temTangentes);
                if (!gruposTemp.TryGetValue(chave, out AcumuladorGrupo grupo))
                {
                    grupo = poolGrupos.Count > 0 ? poolGrupos.Pop() : new AcumuladorGrupo();
                    grupo.instancias.Clear();
                    grupo.totalVertices = 0;
                    gruposTemp[chave] = grupo;
                }
                grupo.instancias.Add(new CombineInstance
                {
                    mesh = malha,
                    subMeshIndex = s,
                    transform = matrizNoLote,
                });
                grupo.totalVertices += vertices;
            }

            return true;
        }

        private LoteCombinado ObterOuCriarLote(Bloco bloco, int indice)
        {
            if (indice < bloco.lotes.Count) return bloco.lotes[indice];

            var objeto = new GameObject($"Lote_{bloco.coordenada.x}_{bloco.coordenada.y}_{bloco.coordenada.z}_{indice}");
            objeto.transform.SetParent(conteiner, false);
            objeto.transform.localPosition = Vector3.zero;
            objeto.transform.localRotation = Quaternion.identity;
            objeto.transform.localScale = Vector3.one;

            var lote = new LoteCombinado
            {
                objeto = objeto,
                filtro = objeto.AddComponent<MeshFilter>(),
                renderer = objeto.AddComponent<MeshRenderer>(),
            };
            bloco.lotes.Add(lote);
            return lote;
        }

        private void LimparLote(LoteCombinado lote)
        {
            if (lote.filtro != null) lote.filtro.sharedMesh = null;
            if (lote.malha != null)
            {
                Destroy(lote.malha);
                lote.malha = null;
            }
            if (lote.objeto != null) lote.objeto.SetActive(false);
        }

        private void SuspenderLotesBloco(Bloco bloco)
        {
            for (int i = 0; i < bloco.lotes.Count; i++)
            {
                if (bloco.lotes[i].objeto != null) bloco.lotes[i].objeto.SetActive(false);
            }
            bloco.temLoteAtivo = false;
            bloco.urgente = false;
            for (int p = 0; p < bloco.pecas.Count; p++)
            {
                PecaRegistrada peca = bloco.pecas[p];
                if (peca.raiz != null) RestaurarRenderersPeca(peca);
            }
        }

        private void DevolverGruposTemp()
        {
            foreach (AcumuladorGrupo grupo in gruposTemp.Values)
            {
                grupo.instancias.Clear();
                grupo.totalVertices = 0;
                poolGrupos.Push(grupo);
            }
            gruposTemp.Clear();
        }

        private static bool AlgumRendererCombinado(PecaRegistrada peca)
        {
            for (int i = 0; i < peca.combinadoAtualmente.Count; i++)
            {
                if (peca.combinadoAtualmente[i]) return true;
            }
            return false;
        }

        private static void RestaurarRenderersPeca(PecaRegistrada peca)
        {
            for (int i = 0; i < peca.renderers.Count; i++)
            {
                if (!peca.controlado[i]) continue;
                MeshRenderer mr = peca.renderers[i];
                if (mr != null) mr.enabled = true;
                peca.combinadoAtualmente[i] = false;
            }
        }

        private void AtualizarEstatisticas()
        {
            int blocosAtivos = 0;
            int malhas = 0;
            int combinados = 0;
            int fora = 0;

            foreach (Bloco bloco in blocos.Values)
            {
                bool ativo = false;
                for (int i = 0; i < bloco.lotes.Count; i++)
                {
                    if (bloco.lotes[i].objeto != null && bloco.lotes[i].objeto.activeSelf)
                    {
                        malhas++;
                        ativo = true;
                    }
                }
                if (ativo) blocosAtivos++;

                for (int p = 0; p < bloco.pecas.Count; p++)
                {
                    PecaRegistrada peca = bloco.pecas[p];
                    for (int r = 0; r < peca.controlado.Count; r++)
                    {
                        if (!peca.controlado[r]) continue;
                        if (peca.combinadoAtualmente[r]) combinados++;
                        else fora++;
                    }
                }
            }

            QuantidadeChunksAtivos = blocosAtivos;
            QuantidadeMalhasCombinadas = malhas;
            QuantidadeRenderersCombinados = combinados;
            QuantidadeRenderersFora = fora;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || JOGO_TESTE
        private void VerificarLogDiagnostico()
        {
            if (logDiagnosticoEmitido || pecasPorObjeto.Count == 0) return;

            // Espera 2 quadros estáveis sem blocos sujos para incluir montagens feitas no quadro seguinte (ex.: CenaEstresse).
            quadrosEstaveisLog++;
            if (quadrosEstaveisLog < 2) return;

            logDiagnosticoEmitido = true;
            aguardandoLogDiagnostico = false;

            int originaisDesligados = 0;
            int originaisLigados = 0;
            foreach (Bloco bloco in blocos.Values)
            {
                for (int p = 0; p < bloco.pecas.Count; p++)
                {
                    PecaRegistrada peca = bloco.pecas[p];
                    if (peca.raiz == null) continue;
                    for (int r = 0; r < peca.renderers.Count; r++)
                    {
                        if (!peca.controlado[r]) continue;
                        MeshRenderer mr = peca.renderers[r];
                        if (mr == null) continue;
                        if (mr.enabled) originaisLigados++;
                        else originaisDesligados++;
                    }
                }
            }

            Debug.Log($"[Combinador] blocos={QuantidadeChunksAtivos} lotes={QuantidadeMalhasCombinadas} " +
                      $"originais_desligados={originaisDesligados} originais_ligados={originaisLigados}");
        }
#endif

        private int CalcularAndar(Transform origem)
        {
            float yLocal = PosicaoNoEspacoLocal(origem, transform).y;
            return Mathf.FloorToInt((yLocal + FolgaBaseAndar) / AlturaAndar);
        }

        private static Vector3 PosicaoNoEspacoLocal(Transform origem, Transform referencia)
        {
            if (origem == referencia) return Vector3.zero;
            if (origem.parent == referencia) return origem.localPosition;
            return MatrizNoEspacoLocal(origem, referencia).MultiplyPoint3x4(Vector3.zero);
        }

        private static Matrix4x4 MatrizNoEspacoLocal(Transform origem, Transform referencia)
        {
            Matrix4x4 matriz = Matrix4x4.identity;
            Transform atual = origem;
            while (atual != null && atual != referencia)
            {
                matriz = Matrix4x4.TRS(atual.localPosition, atual.localRotation, atual.localScale) * matriz;
                atual = atual.parent;
            }
            if (atual == referencia) return matriz;
            return referencia.worldToLocalMatrix * origem.localToWorldMatrix;
        }

        private static Vector3Int ChaveBloco(Vector2Int celula, int andar)
        {
            return new Vector3Int(
                DividirPiso(celula.x + DeslocamentoBloco, TamanhoBloco),
                andar,
                DividirPiso(celula.y + DeslocamentoBloco, TamanhoBloco));
        }

        private static int DividirPiso(int valor, int divisor)
        {
            int quociente = valor / divisor;
            int resto = valor % divisor;
            if (resto != 0 && ((resto < 0) ^ (divisor < 0))) quociente--;
            return quociente;
        }
    }
}

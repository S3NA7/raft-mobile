using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Construcao
{
    /// <summary>
    /// P9-02 / M0-02: combina por material e modo de sombra as malhas estáticas da jangada (fundações,
    /// flutuadores, paredes e pilares) em malhas filhas no espaço local da jangada, reduzindo as chamadas
    /// de desenho sem prejudicar o recorte da câmera nem inflar triângulos no passe de sombra.
    ///
    /// - Os objetos originais continuam intactos (colisores, PecaJangada, dano, reparo, construção e save);
    ///   somente os MeshRenderers combinados são desligados (o que também desliga a projeção de sombra deles).
    /// - Estações não são registradas aqui e ficam separadas.
    /// - Particiona a estrutura (fundações, paredes e pilares — 83% dos triângulos em 2 materiais) em setores
    ///   finos de 3×3 células alinhados à origem, preservando o frustum culling em jangadas grandes (10×10 = 16
    ///   setores simétricos [2,3|3,2]).
    /// - Particiona os flutuadores submersos sob o piso (4 materiais leves em triângulos) em setores maiores de
    ///   5×5 células (10×10 = 4 setores [5|5]), evitando explosão de chamadas de desenho por material.
    /// - No andar 0 (nível do mar), piso da fundação e flutuadores submersos não precisam projetar sombra
    ///   (o oceano não recebe sombras e nada fica sob o convés além dos próprios flutuadores), mantendo
    ///   receiveShadows intacto e ShadowCastingMode original em paredes, pilares e andares superiores.
    /// - Recombina apenas os blocos sujos, no máximo 1 bloco por quadro, com prioridade para blocos que
    ///   tiveram peça removida ou destacada (sem nunca desenhar em dobro).
    /// - Zero alocação por quadro quando nada muda.
    /// - Tudo fica no espaço local da jangada, compatível com a OrigemFlutuante.
    /// </summary>
    [DefaultExecutionOrder(90)]
    public class CombinadorMalhasJangada : MonoBehaviour
    {
        private const int TamanhoBloco = 3;
        private const int TamanhoBlocoSubmerso = 5;
        private const float AlturaAndar = 2.5f;
        private const float FolgaBaseAndar = AlturaAndar * 0.5f; // y em [-1,25..+1,25) cai no andar 0 (inclui flutuadores submersos)
        private const float LimiteTopoSubmerso = -0.10f; // flutuadores sob as tábuas ficam abaixo de -0,16 m
        private const float LimiteTopoPisoNivelMar = 0.06f; // tábuas, amarras e pinos do piso ficam até +0,01 m; paredes/pilares passam de 1,4 m
        private const int LimiteVerticesUInt16 = 65535;

        [Tooltip("Omite projeção de sombra do piso no nível do mar e dos flutuadores submersos (o oceano não recebe sombras; paredes, pilares e andares superiores continuam projetando).")]
        [SerializeField] private bool omitirSombraPisoSubmerso = true;

        private readonly struct ChaveBlocoEspacial : IEquatable<ChaveBlocoEspacial>
        {
            public readonly int x;
            public readonly int andar;
            public readonly int z;
            public readonly bool submerso;

            public ChaveBlocoEspacial(int x, int andar, int z, bool submerso)
            {
                this.x = x;
                this.andar = andar;
                this.z = z;
                this.submerso = submerso;
            }

            public bool Equals(ChaveBlocoEspacial outro)
            {
                return x == outro.x
                    && andar == outro.andar
                    && z == outro.z
                    && submerso == outro.submerso;
            }

            public override bool Equals(object obj) => obj is ChaveBlocoEspacial outro && Equals(outro);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = x;
                    h = (h * 397) ^ andar;
                    h = (h * 397) ^ z;
                    h = (h * 397) ^ (submerso ? 1 : 0);
                    return h;
                }
            }
        }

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
            public int andar;
            public ChaveBlocoEspacial blocoEstrutura;
            public ChaveBlocoEspacial blocoSubmerso;
            public bool temEstrutura;
            public bool temSubmerso;
            public bool destacada;
            public readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
            public readonly List<MeshFilter> filtros = new List<MeshFilter>();
            public readonly List<bool> controlado = new List<bool>();
            public readonly List<bool> combinadoAtualmente = new List<bool>();
            public readonly List<bool> ehSubmerso = new List<bool>();
        }

        private sealed class LoteCombinado
        {
            public GameObject objeto;
            public MeshFilter filtro;
            public MeshRenderer renderer;
            public Mesh malha;
            public int triangulos;
        }

        private sealed class Bloco
        {
            public ChaveBlocoEspacial chave;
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

        private readonly Dictionary<ChaveBlocoEspacial, Bloco> blocos = new Dictionary<ChaveBlocoEspacial, Bloco>();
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

            ChaveBlocoEspacial coordEstrutura = ChaveBloco(celula, andar, submerso: false);
            ChaveBlocoEspacial coordSubmerso = ChaveBloco(celula, andar, submerso: true);

            var peca = new PecaRegistrada
            {
                raiz = raiz,
                andar = andar,
                blocoEstrutura = coordEstrutura,
                blocoSubmerso = coordSubmerso,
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

                bool submerso = EhRendererSubmerso(mf, andar);
                bool gerenciado = mr.enabled;
                peca.renderers.Add(mr);
                peca.filtros.Add(mf);
                // Só gerenciamos renderers que nasceram ligados; renderers desligados de propósito permanecem intocados.
                peca.controlado.Add(gerenciado);
                peca.combinadoAtualmente.Add(false);
                peca.ehSubmerso.Add(submerso);

                if (gerenciado)
                {
                    if (submerso) peca.temSubmerso = true;
                    else peca.temEstrutura = true;
                }
            }
            bufferRenderers.Clear();

            if (peca.temEstrutura)
            {
                Bloco bloco = ObterOuCriarBloco(coordEstrutura);
                bloco.pecas.Add(peca);
                MarcarBlocoSujo(bloco, urgente: false);
            }
            if (peca.temSubmerso)
            {
                Bloco bloco = ObterOuCriarBloco(coordSubmerso);
                bloco.pecas.Add(peca);
                MarcarBlocoSujo(bloco, urgente: false);
            }

            pecasPorObjeto[raiz] = peca;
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

            bool combinadaEstrutura = false;
            bool combinadaSubmerso = false;
            for (int i = 0; i < peca.renderers.Count; i++)
            {
                if (!peca.controlado[i]) continue;
                if (peca.combinadoAtualmente[i])
                {
                    if (peca.ehSubmerso[i]) combinadaSubmerso = true;
                    else combinadaEstrutura = true;
                }
                peca.combinadoAtualmente[i] = false;
                MeshRenderer mr = peca.renderers[i];
                if (mr != null)
                {
                    // Ao destruir, desliga imediatamente para não piscar 1 quadro antes do Destroy().
                    // Ao re-registrar, restaura para preservar o estado original antes da nova coleta.
                    mr.enabled = restaurarRenderers;
                }
            }

            if (peca.temEstrutura && blocos.TryGetValue(peca.blocoEstrutura, out Bloco blocoEst))
            {
                blocoEst.pecas.Remove(peca);
                MarcarBlocoSujo(blocoEst, urgente: combinadaEstrutura && blocoEst.temLoteAtivo);
            }
            if (peca.temSubmerso && blocos.TryGetValue(peca.blocoSubmerso, out Bloco blocoSub))
            {
                blocoSub.pecas.Remove(peca);
                MarcarBlocoSujo(blocoSub, urgente: combinadaSubmerso && blocoSub.temLoteAtivo);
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

            bool urgenteEstrutura = false;
            bool urgenteSubmerso = false;
            if (destacada)
            {
                urgenteEstrutura = AlgumRendererCombinado(peca, submerso: false);
                urgenteSubmerso = AlgumRendererCombinado(peca, submerso: true);
                RestaurarRenderersPeca(peca);
            }

            if (peca.temEstrutura && blocos.TryGetValue(peca.blocoEstrutura, out Bloco blocoEst))
            {
                MarcarBlocoSujo(blocoEst, urgente: urgenteEstrutura && blocoEst.temLoteAtivo);
            }
            if (peca.temSubmerso && blocos.TryGetValue(peca.blocoSubmerso, out Bloco blocoSub))
            {
                MarcarBlocoSujo(blocoSub, urgente: urgenteSubmerso && blocoSub.temLoteAtivo);
            }
        }

        /// <summary>
        /// Verifica se algum MeshRenderer da peça passou a usar ou deixou de usar MaterialPropertyBlock
        /// e agenda recombinação apenas do bloco afetado.
        /// </summary>
        public void NotificarMudancaVisualPeca(GameObject raiz)
        {
            if (raiz == null || !pecasPorObjeto.TryGetValue(raiz, out PecaRegistrada peca)) return;

            bool precisaEstrutura = false;
            bool urgenteEstrutura = false;
            bool precisaSubmerso = false;
            bool urgenteSubmerso = false;

            for (int i = 0; i < peca.renderers.Count; i++)
            {
                if (!peca.controlado[i]) continue;
                MeshRenderer mr = peca.renderers[i];
                if (mr == null) continue;
                bool submerso = peca.ehSubmerso[i];
                bool temBloco = mr.HasPropertyBlock();
                if (temBloco && peca.combinadoAtualmente[i])
                {
                    mr.enabled = true;
                    peca.combinadoAtualmente[i] = false;
                    if (submerso)
                    {
                        precisaSubmerso = true;
                        urgenteSubmerso = true;
                    }
                    else
                    {
                        precisaEstrutura = true;
                        urgenteEstrutura = true;
                    }
                }
                else if (!temBloco && !peca.combinadoAtualmente[i] && !peca.destacada)
                {
                    if (submerso) precisaSubmerso = true;
                    else precisaEstrutura = true;
                }
            }

            if (precisaEstrutura && peca.temEstrutura && blocos.TryGetValue(peca.blocoEstrutura, out Bloco blocoEst))
            {
                MarcarBlocoSujo(blocoEst, urgente: urgenteEstrutura && blocoEst.temLoteAtivo);
            }
            if (precisaSubmerso && peca.temSubmerso && blocos.TryGetValue(peca.blocoSubmerso, out Bloco blocoSub))
            {
                MarcarBlocoSujo(blocoSub, urgente: urgenteSubmerso && blocoSub.temLoteAtivo);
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
                    lote.triangulos = 0;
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

        private Bloco ObterOuCriarBloco(ChaveBlocoEspacial chave)
        {
            if (!blocos.TryGetValue(chave, out Bloco bloco))
            {
                bloco = new Bloco { chave = chave };
                blocos[chave] = bloco;
            }
            return bloco;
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

            bool blocoSubmerso = bloco.chave.submerso;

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
                    RestaurarRenderersPecaDoBloco(peca, blocoSubmerso);
                    continue;
                }

                for (int i = 0; i < peca.renderers.Count; i++)
                {
                    if (!peca.controlado[i] || peca.ehSubmerso[i] != blocoSubmerso) continue;
                    MeshRenderer mr = peca.renderers[i];
                    MeshFilter mf = peca.filtros[i];
                    if (mr == null || mf == null) continue;

                    if (!TentarAdicionarRenderer(mr, mf, paraPivoBloco, bloco.chave.andar, blocoSubmerso))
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
            string prefixo = blocoSubmerso ? "Sub" : "Est";
            foreach (KeyValuePair<ChaveGrupo, AcumuladorGrupo> par in gruposTemp)
            {
                AcumuladorGrupo grupo = par.Value;
                if (grupo.instancias.Count == 0) continue;

                var malha = new Mesh
                {
                    name = $"Jangada_{prefixo}_{bloco.chave.x}_{bloco.chave.andar}_{bloco.chave.z}_{par.Key.material.name}",
                    indexFormat = grupo.totalVertices >= LimiteVerticesUInt16 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                };
                malha.CombineMeshes(grupo.instancias.ToArray(), true, true, false);
                int triangulosLote = ContarTriangulosMalha(malha);
                if (malha.vertexCount == 0 || triangulosLote == 0)
                {
                    Destroy(malha);
                    continue;
                }
                // Recalcula o AABB exato dos vértices deste setor antes de liberar os dados na CPU.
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
                lote.triangulos = triangulosLote;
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

        private bool TentarAdicionarRenderer(MeshRenderer mr, MeshFilter mf, Matrix4x4 paraPivoBloco,
            int andar, bool submerso)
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

            bool temSubmalhaValida = false;
            for (int s = 0; s < malha.subMeshCount; s++)
            {
                if (malha.GetIndexCount(s) == 0u) continue;
                if (bufferMateriais[s] == null) return false;
                temSubmalhaValida = true;
            }
            if (!temSubmalhaValida) return false;

            Matrix4x4 matrizNoLote = paraPivoBloco * matrizLocal;
            float topoLocalY = TopoLocalY(malha, matrizLocal);
            bool temCores = malha.HasVertexAttribute(VertexAttribute.Color);
            bool temTangentes = malha.HasVertexAttribute(VertexAttribute.Tangent);
            ShadowCastingMode sombras = ResolverModoSombra(mr.shadowCastingMode, andar, submerso, topoLocalY);
            bool recebeSombras = mr.receiveShadows;
            int camada = mr.gameObject.layer;
            int vertices = malha.vertexCount;

            for (int s = 0; s < malha.subMeshCount; s++)
            {
                if (malha.GetIndexCount(s) == 0u) continue;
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

        private ShadowCastingMode ResolverModoSombra(ShadowCastingMode original, int andar, bool submerso, float topoLocalY)
        {
            if (original == ShadowCastingMode.Off || !omitirSombraPisoSubmerso) return original;
            if (submerso) return ShadowCastingMode.Off;
            // Piso do andar 0 (nível do mar): o oceano não recebe sombras; paredes, pilares e andares > 0 mantêm sombra.
            if (andar == 0 && topoLocalY <= LimiteTopoPisoNivelMar) return ShadowCastingMode.Off;
            return original;
        }

        private LoteCombinado ObterOuCriarLote(Bloco bloco, int indice)
        {
            if (indice < bloco.lotes.Count) return bloco.lotes[indice];

            string prefixo = bloco.chave.submerso ? "Sub" : "Est";
            var objeto = new GameObject($"Lote_{prefixo}_{bloco.chave.x}_{bloco.chave.andar}_{bloco.chave.z}_{indice}");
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
            lote.triangulos = 0;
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
            bool submerso = bloco.chave.submerso;
            for (int p = 0; p < bloco.pecas.Count; p++)
            {
                PecaRegistrada peca = bloco.pecas[p];
                if (peca.raiz != null) RestaurarRenderersPecaDoBloco(peca, submerso);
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

        private static bool AlgumRendererCombinado(PecaRegistrada peca, bool submerso)
        {
            for (int i = 0; i < peca.combinadoAtualmente.Count; i++)
            {
                if (peca.ehSubmerso[i] == submerso && peca.combinadoAtualmente[i]) return true;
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

        private static void RestaurarRenderersPecaDoBloco(PecaRegistrada peca, bool submerso)
        {
            for (int i = 0; i < peca.renderers.Count; i++)
            {
                if (!peca.controlado[i] || peca.ehSubmerso[i] != submerso) continue;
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
            }

            foreach (PecaRegistrada peca in pecasPorObjeto.Values)
            {
                for (int r = 0; r < peca.controlado.Count; r++)
                {
                    if (!peca.controlado[r]) continue;
                    if (peca.combinadoAtualmente[r]) combinados++;
                    else fora++;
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

            int triCombinados = 0;
            int lotesComSombra = 0;
            int triSombra = 0;

            foreach (Bloco bloco in blocos.Values)
            {
                for (int i = 0; i < bloco.lotes.Count; i++)
                {
                    LoteCombinado lote = bloco.lotes[i];
                    if (lote.objeto == null || !lote.objeto.activeSelf) continue;
                    triCombinados += lote.triangulos;
                    if (lote.renderer != null && lote.renderer.shadowCastingMode != ShadowCastingMode.Off)
                    {
                        lotesComSombra++;
                        triSombra += lote.triangulos;
                    }
                }
            }

            int originaisDesligados = 0;
            int originaisLigados = 0;
            int triOriginais = 0;
            int triSombraOriginais = 0;
            int duplicados = 0;
            int pecasMultiLote = 0;

            var renderersVistos = new HashSet<MeshRenderer>();
            var lotesDaPeca = new HashSet<(bool submerso, ChaveGrupo grupo)>();

            foreach (PecaRegistrada peca in pecasPorObjeto.Values)
            {
                if (peca.raiz == null) continue;
                lotesDaPeca.Clear();

                for (int r = 0; r < peca.renderers.Count; r++)
                {
                    if (!peca.controlado[r]) continue;
                    MeshRenderer mr = peca.renderers[r];
                    if (mr == null) continue;

                    if (!renderersVistos.Add(mr)) duplicados++;

                    if (mr.enabled && mr.gameObject.activeInHierarchy) originaisLigados++;
                    else if (!mr.enabled) originaisDesligados++;

                    if (!peca.combinadoAtualmente[r]) continue;

                    MeshFilter mf = peca.filtros[r];
                    Mesh malha = mf != null ? mf.sharedMesh : null;
                    if (malha == null) continue;

                    int triRenderer = ContarTriangulosMalha(malha);
                    triOriginais += triRenderer;
                    if (mr.shadowCastingMode != ShadowCastingMode.Off)
                    {
                        triSombraOriginais += triRenderer;
                    }

                    bufferMateriais.Clear();
                    mr.GetSharedMaterials(bufferMateriais);
                    Matrix4x4 matrizLocal = MatrizNoEspacoLocal(mf.transform, transform);
                    float topoLocalY = TopoLocalY(malha, matrizLocal);
                    bool submerso = peca.ehSubmerso[r];
                    ShadowCastingMode sombras = ResolverModoSombra(mr.shadowCastingMode, peca.andar, submerso, topoLocalY);
                    bool temCores = malha.HasVertexAttribute(VertexAttribute.Color);
                    bool temTangentes = malha.HasVertexAttribute(VertexAttribute.Tangent);
                    int camada = mr.gameObject.layer;

                    int limiteSub = Mathf.Min(malha.subMeshCount, bufferMateriais.Count);
                    for (int s = 0; s < limiteSub; s++)
                    {
                        if (malha.GetIndexCount(s) == 0u || bufferMateriais[s] == null) continue;
                        var chave = new ChaveGrupo(bufferMateriais[s], sombras, mr.receiveShadows, camada, temCores, temTangentes);
                        lotesDaPeca.Add((submerso, chave));
                    }
                }

                if (lotesDaPeca.Count > 1) pecasMultiLote++;
            }

            Debug.Log($"[Combinador] blocos={QuantidadeChunksAtivos} lotes={QuantidadeMalhasCombinadas} " +
                      $"originais_desligados={originaisDesligados} originais_ligados={originaisLigados} " +
                      $"tri_combinados={triCombinados} tri_originais={triOriginais} " +
                      $"lotes_com_sombra={lotesComSombra} tri_sombra={triSombra} " +
                      $"tri_sombra_originais={triSombraOriginais} duplicados={duplicados} " +
                      $"pecas_multi_lote={pecasMultiLote}");
        }
#endif

        private bool EhRendererSubmerso(MeshFilter mf, int andar)
        {
            if (andar != 0 || mf == null || mf.sharedMesh == null) return false;
            Matrix4x4 matrizLocal = MatrizNoEspacoLocal(mf.transform, transform);
            return TopoLocalY(mf.sharedMesh, matrizLocal) <= LimiteTopoSubmerso;
        }

        private static float TopoLocalY(Mesh malha, Matrix4x4 matrizLocal)
        {
            Bounds b = malha.bounds;
            float centroY = matrizLocal.MultiplyPoint3x4(b.center).y;
            float meiaAltura = Mathf.Abs(matrizLocal.m10) * b.extents.x
                + Mathf.Abs(matrizLocal.m11) * b.extents.y
                + Mathf.Abs(matrizLocal.m12) * b.extents.z;
            return centroY + meiaAltura;
        }

        private static int ContarTriangulosMalha(Mesh malha)
        {
            if (malha == null) return 0;
            int total = 0;
            int subMalhas = malha.subMeshCount;
            for (int s = 0; s < subMalhas; s++)
            {
                if (malha.GetTopology(s) == MeshTopology.Triangles)
                {
                    total += (int)(malha.GetIndexCount(s) / 3u);
                }
            }
            return total;
        }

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

        private static ChaveBlocoEspacial ChaveBloco(Vector2Int celula, int andar, bool submerso)
        {
            int tamanho = submerso ? TamanhoBlocoSubmerso : TamanhoBloco;
            return new ChaveBlocoEspacial(
                DividirPiso(celula.x, tamanho),
                andar,
                DividirPiso(celula.y, tamanho),
                submerso);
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

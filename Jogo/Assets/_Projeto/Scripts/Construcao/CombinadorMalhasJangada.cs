using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Jogo.Construcao
{
    /// <summary>
    /// P9-02: combina por material as malhas estáticas da jangada (fundações, flutuadores, paredes e pilares)
    /// em poucas malhas filhas no espaço local da jangada, reduzindo drasticamente as chamadas de desenho.
    ///
    /// - Os objetos originais continuam intactos (colisores, PecaJangada, dano, reparo, construção e save);
    ///   somente os MeshRenderers combinados são desligados.
    /// - Estações não são registradas aqui e ficam separadas.
    /// - Divide a grade em chunks de 12x12 células (centrados na origem, então jangadas até 12x12 como a
    ///   inicial 2x2 e a de estresse 10x10 ficam em 1 chunk único) e recombina no máximo 1 vez por quadro
    ///   apenas os chunks marcados como sujos.
    /// - Zero alocação por quadro quando nada muda.
    /// - Peças que usam MaterialPropertyBlock (ex.: piscando ao levar dano) ou marcadas como destacadas
    ///   ficam fora da combinação enquanto piscam, mantendo seus MeshRenderers originais ligados.
    /// </summary>
    [DefaultExecutionOrder(90)]
    public class CombinadorMalhasJangada : MonoBehaviour
    {
        private const int TamanhoChunk = 12;
        private const int DeslocamentoChunk = TamanhoChunk / 2; // [-6..+5] no chunk (0,0)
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
                return ReferenceEquals(material, outro.material)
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
            public Vector2Int chunk;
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

        private sealed class Chunk
        {
            public Vector2Int coordenada;
            public bool sujo;
            public readonly List<PecaRegistrada> pecas = new List<PecaRegistrada>();
            public readonly List<LoteCombinado> lotes = new List<LoteCombinado>();
        }

        private sealed class AcumuladorGrupo
        {
            public readonly List<CombineInstance> instancias = new List<CombineInstance>();
            public int totalVertices;
        }

        private readonly Dictionary<Vector2Int, Chunk> chunks = new Dictionary<Vector2Int, Chunk>();
        private readonly Dictionary<GameObject, PecaRegistrada> pecasPorObjeto = new Dictionary<GameObject, PecaRegistrada>();
        private readonly List<Chunk> chunksSujos = new List<Chunk>();
        private readonly Dictionary<ChaveGrupo, AcumuladorGrupo> gruposTemp = new Dictionary<ChaveGrupo, AcumuladorGrupo>();
        private readonly Stack<AcumuladorGrupo> poolGrupos = new Stack<AcumuladorGrupo>();
        private readonly List<MeshRenderer> bufferRenderers = new List<MeshRenderer>();
        private readonly List<Material> bufferMateriais = new List<Material>();
        private readonly HashSet<Mesh> malhasAvisadas = new HashSet<Mesh>();

        private Transform conteiner;
        private bool temChunkSujo;

        public int QuantidadeChunksAtivos { get; private set; }
        public int QuantidadeMalhasCombinadas { get; private set; }
        public int QuantidadeRenderersCombinados { get; private set; }
        public int QuantidadeRenderersFora { get; private set; }

        /// <summary>Registra uma peça estática (fundação+flutuadores, parede, pilar) para entrar na combinação.</summary>
        public void RegistrarPeca(GameObject raiz, Vector2Int celula)
        {
            if (raiz == null) return;
            if (pecasPorObjeto.ContainsKey(raiz)) RemoverPeca(raiz);

            Vector2Int coordChunk = ChaveChunk(celula);
            if (!chunks.TryGetValue(coordChunk, out Chunk chunk))
            {
                chunk = new Chunk { coordenada = coordChunk };
                chunks[coordChunk] = chunk;
            }

            var peca = new PecaRegistrada
            {
                raiz = raiz,
                chunk = coordChunk,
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

            chunk.pecas.Add(peca);
            pecasPorObjeto[raiz] = peca;
            MarcarChunkSujo(chunk);
        }

        /// <summary>Remove uma peça registrada (ex.: destruída pelo tubarão) e agenda recombinação do chunk.</summary>
        public void RemoverPeca(GameObject raiz)
        {
            if (raiz == null || !pecasPorObjeto.TryGetValue(raiz, out PecaRegistrada peca)) return;
            pecasPorObjeto.Remove(raiz);

            // Desliga os renderers desta peça imediatamente para não piscar 1 quadro antes do Destroy().
            for (int i = 0; i < peca.renderers.Count; i++)
            {
                if (peca.controlado[i] && peca.renderers[i] != null)
                {
                    peca.renderers[i].enabled = false;
                }
            }

            if (chunks.TryGetValue(peca.chunk, out Chunk chunk))
            {
                chunk.pecas.Remove(peca);
                MarcarChunkSujo(chunk);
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

            if (destacada)
            {
                RestaurarRenderersPeca(peca);
            }

            if (chunks.TryGetValue(peca.chunk, out Chunk chunk))
            {
                MarcarChunkSujo(chunk);
            }
        }

        /// <summary>
        /// Verifica se algum MeshRenderer da peça passou a usar ou deixou de usar MaterialPropertyBlock
        /// e agenda recombinação apenas do chunk afetado.
        /// </summary>
        public void NotificarMudancaVisualPeca(GameObject raiz)
        {
            if (raiz == null || !pecasPorObjeto.TryGetValue(raiz, out PecaRegistrada peca)) return;

            bool precisaRecombinar = false;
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
                }
                else if (!temBloco && !peca.combinadoAtualmente[i] && !peca.destacada)
                {
                    precisaRecombinar = true;
                }
            }

            if (precisaRecombinar && chunks.TryGetValue(peca.chunk, out Chunk chunk))
            {
                MarcarChunkSujo(chunk);
            }
        }

        /// <summary>Descarta o registro de todas as peças (usado quando a jangada é totalmente reconstruída).</summary>
        public void LimparTudo()
        {
            foreach (Chunk chunk in chunks.Values)
            {
                for (int i = 0; i < chunk.lotes.Count; i++)
                {
                    LimparLote(chunk.lotes[i]);
                }
                chunk.pecas.Clear();
                chunk.sujo = false;
            }
            pecasPorObjeto.Clear();
            chunksSujos.Clear();
            temChunkSujo = false;
            QuantidadeChunksAtivos = 0;
            QuantidadeMalhasCombinadas = 0;
            QuantidadeRenderersCombinados = 0;
            QuantidadeRenderersFora = 0;
        }

        private void OnEnable()
        {
            if (conteiner != null) conteiner.gameObject.SetActive(true);
            foreach (Chunk chunk in chunks.Values)
            {
                if (chunk.pecas.Count > 0) MarcarChunkSujo(chunk);
            }
        }

        private void OnDisable()
        {
            foreach (PecaRegistrada peca in pecasPorObjeto.Values)
            {
                RestaurarRenderersPeca(peca);
            }
            if (conteiner != null) conteiner.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            foreach (Chunk chunk in chunks.Values)
            {
                for (int i = 0; i < chunk.lotes.Count; i++)
                {
                    LoteCombinado lote = chunk.lotes[i];
                    if (lote.malha != null) Destroy(lote.malha);
                    lote.malha = null;
                }
            }
            chunks.Clear();
            pecasPorObjeto.Clear();
            chunksSujos.Clear();
        }

        private void LateUpdate()
        {
            if (!temChunkSujo) return;
            RecombinarSujos();
        }

        private void MarcarChunkSujo(Chunk chunk)
        {
            if (!chunk.sujo)
            {
                chunk.sujo = true;
                chunksSujos.Add(chunk);
            }
            temChunkSujo = true;
        }

        private void RecombinarSujos()
        {
            temChunkSujo = false;
            GarantirConteiner();

            for (int i = 0; i < chunksSujos.Count; i++)
            {
                Chunk chunk = chunksSujos[i];
                if (!chunk.sujo) continue;
                RecombinarChunk(chunk);
            }
            chunksSujos.Clear();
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

        private void RecombinarChunk(Chunk chunk)
        {
            chunk.sujo = false;
            DevolverGruposTemp();

            for (int p = chunk.pecas.Count - 1; p >= 0; p--)
            {
                PecaRegistrada peca = chunk.pecas[p];
                if (peca.raiz == null)
                {
                    chunk.pecas.RemoveAt(p);
                    continue;
                }

                if (peca.destacada)
                {
                    RestaurarRenderersPeca(peca);
                    continue;
                }

                if (!peca.raiz.activeInHierarchy) continue;

                for (int i = 0; i < peca.renderers.Count; i++)
                {
                    if (!peca.controlado[i]) continue;
                    MeshRenderer mr = peca.renderers[i];
                    MeshFilter mf = peca.filtros[i];
                    if (mr == null || mf == null) continue;

                    if (!TentarAdicionarRenderer(mr, mf))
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

                LoteCombinado lote = ObterOuCriarLote(chunk, indiceLote);
                if (lote.malha != null)
                {
                    Destroy(lote.malha);
                    lote.malha = null;
                }

                var malha = new Mesh
                {
                    name = $"Jangada_{chunk.coordenada.x}_{chunk.coordenada.y}_{par.Key.material.name}",
                    indexFormat = grupo.totalVertices > LimiteVerticesUInt16 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                };
                malha.CombineMeshes(grupo.instancias.ToArray(), true, true, false);
                malha.RecalculateBounds();
                // Libera a cópia da malha combinada na CPU: recombinações futuras leem das malhas originais.
                malha.UploadMeshData(true);

                lote.malha = malha;
                lote.filtro.sharedMesh = malha;
                lote.renderer.sharedMaterial = par.Key.material;
                lote.renderer.shadowCastingMode = par.Key.sombras;
                lote.renderer.receiveShadows = par.Key.recebeSombras;
                lote.objeto.layer = par.Key.camada;
                lote.objeto.SetActive(true);
                indiceLote++;
            }

            for (int i = indiceLote; i < chunk.lotes.Count; i++)
            {
                LimparLote(chunk.lotes[i]);
            }

            DevolverGruposTemp();
        }

        private bool TentarAdicionarRenderer(MeshRenderer mr, MeshFilter mf)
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

            Matrix4x4 matriz = MatrizNoEspacoLocal(mf.transform, transform);
            // Escala espelhada (determinante negativo) inverteria a orientação das faces no CombineMeshes.
            if (matriz.determinant < 0f) return false;

            bufferMateriais.Clear();
            mr.GetSharedMaterials(bufferMateriais);
            if (bufferMateriais.Count < malha.subMeshCount) return false;

            for (int s = 0; s < malha.subMeshCount; s++)
            {
                if (bufferMateriais[s] == null) return false;
            }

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
                    transform = matriz,
                });
                grupo.totalVertices += vertices;
            }

            return true;
        }

        private LoteCombinado ObterOuCriarLote(Chunk chunk, int indice)
        {
            if (indice < chunk.lotes.Count) return chunk.lotes[indice];

            var objeto = new GameObject($"Lote_{chunk.coordenada.x}_{chunk.coordenada.y}_{indice}");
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
            chunk.lotes.Add(lote);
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
            int chunksAtivos = 0;
            int malhas = 0;
            int combinados = 0;
            int fora = 0;

            foreach (Chunk chunk in chunks.Values)
            {
                bool ativo = false;
                for (int i = 0; i < chunk.lotes.Count; i++)
                {
                    if (chunk.lotes[i].objeto != null && chunk.lotes[i].objeto.activeSelf)
                    {
                        malhas++;
                        ativo = true;
                    }
                }
                if (ativo) chunksAtivos++;

                for (int p = 0; p < chunk.pecas.Count; p++)
                {
                    PecaRegistrada peca = chunk.pecas[p];
                    for (int r = 0; r < peca.controlado.Count; r++)
                    {
                        if (!peca.controlado[r]) continue;
                        if (peca.combinadoAtualmente[r]) combinados++;
                        else fora++;
                    }
                }
            }

            QuantidadeChunksAtivos = chunksAtivos;
            QuantidadeMalhasCombinadas = malhas;
            QuantidadeRenderersCombinados = combinados;
            QuantidadeRenderersFora = fora;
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

        private static Vector2Int ChaveChunk(Vector2Int celula)
        {
            return new Vector2Int(
                DividirPiso(celula.x + DeslocamentoChunk, TamanhoChunk),
                DividirPiso(celula.y + DeslocamentoChunk, TamanhoChunk));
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

using System.Collections.Generic;
using Jogo.Core;
using Jogo.Interacao;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>Escolha pura da aparência: não depende da cena, da posição nem da ordem de criação.</summary>
    public static class EntulhoVariante
    {
        public static bool ECaixote(int semente)
        {
            unchecked
            {
                uint hash = (uint)semente;
                hash ^= hash >> 16;
                hash *= 0x7feb352du;
                hash ^= hash >> 15;
                hash *= 0x846ca68bu;
                hash ^= hash >> 16;
                return hash % 3u == 2u;
            }
        }
    }

    /// <summary>
    /// Um item solto no mundo: boiando no mar (entulho) ou parado no chão da ilha.
    /// Pode ser pego com o gancho (no mar) ou com o botão Usar (de perto).
    /// </summary>
    public class ItemFlutuante : MonoBehaviour, IInteragivel
    {
        /// <summary>Todos os itens soltos agora. Usado pelo gancho e pela interação.</summary>
        public static readonly List<ItemFlutuante> Todos = new List<ItemFlutuante>();

        public ItemDefinicao Definicao { get; private set; }
        public int Quantidade { get; private set; } = 1;

        /// <summary>Semente deste entulho. Reutilize-a em Criar para reconstruir a mesma aparência.</summary>
        public int SementeVisual { get; private set; }

        /// <summary>true = boia no mar; false = parado no chão (ilha).</summary>
        public bool Boiando { get; set; } = true;

        /// <summary>Preso no gancho: quem move é o gancho.</summary>
        public bool Preso { get; set; }

        /// <summary>Identificador do item da ilha (para o save lembrar que já foi pego).</summary>
        public string IdIlha { get; set; }

        private float fase;
        private string rotulo;
        private int versaoRotulo = -1;
        private string chavePool;
        // Medido uma vez por instância; inclui o giro e a inclinação do entulho.
        private float raioVisual;
        public int Prioridade => 100;
        public bool PodeInteragir(in ContextoInteracao contexto) => contexto.capacidades != null &&
            isActiveAndEnabled && !Preso && Definicao != null;
        public string Rotulo(in ContextoInteracao contexto)
        {
            if (!PodeInteragir(contexto)) return null;
            if (rotulo == null || versaoRotulo != Textos.Versao)
            { rotulo = Textos.F("interacao.pegar", BancoItens.Nome(Definicao.id)); versaoRotulo = Textos.Versao; }
            return rotulo;
        }
        public ResultadoInteracao Interagir(in ContextoInteracao contexto)
        {
            if (!PodeInteragir(contexto)) return ResultadoInteracao.Indisponivel;
            if (!contexto.capacidades.PodeColetar(Definicao.id, Quantidade))
            {
                contexto.capacidades.Avisar(Textos.T("hud.mochila_cheia"));
                return ResultadoInteracao.FaltamRecursos;
            }
            var posicao = transform.position; bool agua = Boiando; string id = Definicao.id;
            Preso = true;
            contexto.capacidades.Coletar(Definicao, Quantidade);
            contexto.capacidades.RegistrarColetaIlha(IdIlha);
            Devolver(); EfeitosColeta.AoColetar(id, posicao, agua);
            return ResultadoInteracao.Concluida;
        }

        /// <summary>Itens que saíram de cena ficam guardados aqui para voltar (sem criar e destruir).</summary>
        private static PoolObjetos pool = new PoolObjetos("Pool de itens");

        /// <summary>Quantos itens foram montados do zero (pool vazio). Usado pelo medidor de lixo.</summary>
        public static int MontadosDoZero { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            Todos.Clear();
            pool = new PoolObjetos("Pool de itens");
            MontadosDoZero = 0;
        }

        /// <summary>
        /// Põe um item no mundo: reaproveita um guardado do mesmo tipo ou monta um novo.
        /// Use sempre isto (e <see cref="Devolver"/>) em vez de criar/destruir.
        /// Sem semente, nasce outro entulho; com semente, a variante é preservada mesmo em outra instância.
        /// </summary>
        public static ItemFlutuante Criar(ItemDefinicao definicao, Vector3 posicao, int quantidade = 1,
            int? sementeVisual = null)
        {
            int semente = sementeVisual ?? Random.Range(0, int.MaxValue);
            // Cada variante tem sua pilha: reutilizar não troca nem remonta o modelo.
            // A chave constante evita concatenar strings a cada nascimento.
            string chave = definicao.id == "barril" && EntulhoVariante.ECaixote(semente)
                ? "barril:caixote" : definicao.id;
            GameObject objeto = pool.TentarPegar(chave);
            ItemFlutuante item;
            if (objeto != null)
            {
                objeto.transform.SetPositionAndRotation(posicao, Quaternion.identity);
                objeto.TryGetComponent(out item);
            }
            else
            {
                objeto = FabricaVisual.CriarItem(definicao, posicao, semente);
                item = objeto.AddComponent<ItemFlutuante>();
                MontadosDoZero++;
            }
            item.SementeVisual = semente;
            item.chavePool = chave;
            item.Configurar(definicao, quantidade);
            item.MedirRaioVisual();
            return item;
        }

        /// <summary>Tira o item do mundo e guarda para reaproveitar (no lugar de Destroy).</summary>
        public void Devolver()
        {
            Preso = false;
            Boiando = true;
            IdIlha = null;
            if (Definicao == null)
            {
                Destroy(gameObject); // sem tipo não dá para reaproveitar
                return;
            }
            pool.Devolver(chavePool ?? Definicao.id, gameObject);
        }

        public void Configurar(ItemDefinicao definicao, int quantidade)
        {
            Definicao = definicao;
            rotulo = null;
            Quantidade = Mathf.Max(1, quantidade);
            fase = Random.value * 10f;
            Preso = false;
            Boiando = true;
            IdIlha = null;
        }

        private void OnEnable() { Todos.Add(this); RegistroInteracao.RegistrarCone(this, transform); }
        private void OnDisable() { Todos.Remove(this); RegistroInteracao.RemoverCone(this); }

        private void MedirRaioVisual()
        {
            if (raioVisual > 0f) return;
            raioVisual = 0.1f;
            // Só quando o pool monta a instância: nenhuma busca/alocação por quadro.
            foreach (MeshFilter filtro in GetComponentsInChildren<MeshFilter>(true))
            {
                if (filtro.sharedMesh == null) continue;
                Bounds limites = filtro.sharedMesh.bounds;
                Matrix4x4 matriz = transform.worldToLocalMatrix * filtro.transform.localToWorldMatrix;
                for (int canto = 0; canto < 8; canto++)
                {
                    Vector3 ponto = limites.center + Vector3.Scale(limites.extents,
                        new Vector3((canto & 1) == 0 ? -1f : 1f,
                            (canto & 2) == 0 ? -1f : 1f, (canto & 4) == 0 ? -1f : 1f));
                    raioVisual = Mathf.Max(raioVisual, matriz.MultiplyPoint3x4(ponto).magnitude);
                }
            }
        }

        private void AfastarDoConves(ref Vector3 posicao)
        {
            var jangada = Partida.Instancia != null ? Partida.Instancia.Jangada : null;
            if (jangada == null || jangada.QuantidadeFundacoes == 0) return;
            Rect limites = jangada.Limites;
            if (limites.width <= 0f || limites.height <= 0f) return;

            // O mar não tem colisão física com o convés: desvia os itens livres pela borda.
            // Usa o volume inteiro do modelo, não apenas seu pivô (tábuas compridas).
            // O retângulo externo também evita entulho preso nos vãos de jangadas em U.
            Transform referencia = jangada.transform;
            Vector3 local = referencia.InverseTransformPoint(posicao);
            float margem = raioVisual + 0.08f;
            float esquerda = local.x - (limites.xMin - margem);
            float direita = limites.xMax + margem - local.x;
            float tras = local.z - (limites.yMin - margem);
            float frente = limites.yMax + margem - local.z;
            if (esquerda <= 0f || direita <= 0f || tras <= 0f || frente <= 0f) return;

            float menor = Mathf.Min(Mathf.Min(esquerda, direita), Mathf.Min(tras, frente));
            if (menor == esquerda) local.x -= esquerda;
            else if (menor == direita) local.x += direita;
            else if (menor == tras) local.z -= tras;
            else local.z += frente;

            // Mantém a altura do mar ao projetar pela jangada inclinada.
            Vector3 cima = referencia.up;
            if (Mathf.Abs(cima.y) > 0.1f)
                local.y = (posicao.y - referencia.position.y
                    - referencia.right.y * local.x - referencia.forward.y * local.z) / cima.y;
            posicao = referencia.TransformPoint(local);
        }

        private void LateUpdate()
        {
            if (Preso || !Boiando || PausaJogo.Pausado || Time.deltaTime <= 0f) return;

            Ondas ondas = Ondas.Instancia;
            if (ondas == null) return;

            Vector3 posicao = transform.position;
            AfastarDoConves(ref posicao);
            posicao.y = ondas.AlturaEm(posicao) + 0.02f;
            transform.position = posicao;
            transform.rotation = Quaternion.Euler(
                Mathf.Sin(Time.time * 1.3f + fase) * 6f,
                fase * 36f,
                Mathf.Cos(Time.time * 1.1f + fase) * 6f);
        }
    }
}

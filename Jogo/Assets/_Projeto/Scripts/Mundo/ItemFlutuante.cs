using System.Collections.Generic;
using Jogo.Core;
using Jogo.Interacao;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.Mundo
{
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

        /// <summary>true = boia no mar; false = parado no chão (ilha).</summary>
        public bool Boiando { get; set; } = true;

        /// <summary>Preso no gancho: quem move é o gancho.</summary>
        public bool Preso { get; set; }

        /// <summary>Identificador do item da ilha (para o save lembrar que já foi pego).</summary>
        public string IdIlha { get; set; }

        private float fase;
        private string rotulo;
        private int versaoRotulo = -1;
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
        /// </summary>
        public static ItemFlutuante Criar(ItemDefinicao definicao, Vector3 posicao, int quantidade = 1)
        {
            GameObject objeto = pool.TentarPegar(definicao.id);
            ItemFlutuante item;
            if (objeto != null)
            {
                objeto.transform.SetPositionAndRotation(posicao, Quaternion.identity);
                item = objeto.GetComponent<ItemFlutuante>();
            }
            else
            {
                objeto = FabricaVisual.CriarItem(definicao, posicao);
                item = objeto.AddComponent<ItemFlutuante>();
                MontadosDoZero++;
            }
            item.Configurar(definicao, quantidade);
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
            pool.Devolver(Definicao.id, gameObject);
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

        private void Update()
        {
            if (Preso || !Boiando) return;

            Ondas ondas = Ondas.Instancia;
            if (ondas == null) return;

            Vector3 posicao = transform.position;
            posicao.y = ondas.AlturaEm(posicao) + 0.02f;
            transform.position = posicao;
            transform.rotation = Quaternion.Euler(
                Mathf.Sin(Time.time * 1.3f + fase) * 6f,
                fase * 36f,
                Mathf.Cos(Time.time * 1.1f + fase) * 6f);
        }
    }
}

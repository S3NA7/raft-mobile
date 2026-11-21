using System.Collections.Generic;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Um item solto no mundo: boiando no mar (entulho) ou parado no chão da ilha.
    /// Pode ser pego com o gancho (no mar) ou com o botão Usar (de perto).
    /// </summary>
    public class ItemFlutuante : MonoBehaviour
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar() => Todos.Clear();

        public void Configurar(ItemDefinicao definicao, int quantidade)
        {
            Definicao = definicao;
            Quantidade = Mathf.Max(1, quantidade);
            fase = Random.value * 10f;
        }

        private void OnEnable() => Todos.Add(this);
        private void OnDisable() => Todos.Remove(this);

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

using System.Collections.Generic;
using Jogo.Core;
using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Volume de calor (E4, GDD seção 9): enquanto o jogador está dentro da caixa, vale o nível desta zona
    /// (o sistema pega o maior). Também pode ser uma zona de SOMBRA (protege um nível, como o chapéu).
    /// Usa a caixa do BoxCollider (trigger) só como forma: o teste é por posição, sem física por quadro.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class ZonaCalor : MonoBehaviour
    {
        [Range(0, LogicaCalor.NivelMaximo)] public int nivel = 1;
        [Tooltip("Zona aberta ao sol: no meio do dia esquenta mais um nível (ex.: Savana).")]
        public bool esquentaAoMeioDia;
        [Tooltip("Sombra (árvore, toldo): não aquece, protege um nível.")]
        public bool sombra;

        private static readonly List<ZonaCalor> ativas = new List<ZonaCalor>(16);
        public static IReadOnlyList<ZonaCalor> Ativas => ativas;

        private BoxCollider caixa;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar() => ativas.Clear();

        private void Awake()
        {
            caixa = GetComponent<BoxCollider>();
            caixa.isTrigger = true;
        }

        private void OnEnable() => ativas.Add(this);
        private void OnDisable() => ativas.Remove(this);

        /// <summary>A posição (mundo) está dentro da caixa desta zona? (acompanha a origem flutuante.)</summary>
        public bool Contem(Vector3 posicao)
        {
            Vector3 local = transform.InverseTransformPoint(posicao) - caixa.center;
            Vector3 meio = caixa.size * 0.5f;
            return Mathf.Abs(local.x) <= meio.x && Mathf.Abs(local.y) <= meio.y && Mathf.Abs(local.z) <= meio.z;
        }
    }
}

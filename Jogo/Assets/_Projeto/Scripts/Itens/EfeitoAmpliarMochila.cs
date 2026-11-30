using UnityEngine;

namespace Jogo.Itens
{
    /// <summary>Alforje (V1-03): aumenta a mochila. Não gasta o item se ela já está no máximo.</summary>
    [CreateAssetMenu(menuName = "Jogo/Efeitos/Ampliar a mochila")]
    public sealed class EfeitoAmpliarMochila : EfeitoItem
    {
        [Min(1)] public int espacos = 4;
        public override bool PodeAplicar(IUsuarioItem usuario, string item) => usuario.PodeAmpliarMochila(espacos);
        public override void Aplicar(IUsuarioItem usuario, string item) => usuario.AmpliarMochila(espacos);
    }
}

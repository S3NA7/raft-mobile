using UnityEngine;
namespace Jogo.Itens
{
    [CreateAssetMenu(menuName = "Jogo/Efeitos/Comer ou beber")]
    public sealed class EfeitoComerBeber : EfeitoItem
    {
        public float fome, sede;
        public override bool PodeAplicar(IUsuarioItem usuario, string item) => !usuario.Caido;
        public override void Aplicar(IUsuarioItem usuario, string item) => usuario.Nutrir(fome, sede);
    }
}

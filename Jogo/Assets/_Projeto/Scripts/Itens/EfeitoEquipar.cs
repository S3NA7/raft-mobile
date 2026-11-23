using UnityEngine;
namespace Jogo.Itens
{
    [CreateAssetMenu(menuName = "Jogo/Efeitos/Equipar")]
    public sealed class EfeitoEquipar : EfeitoItem
    {
        public override bool ConsomeItem => false;
        public override bool PodeAplicar(IUsuarioItem usuario, string item) => usuario.PodeEquipar(item);
        public override void Aplicar(IUsuarioItem usuario, string item) => usuario.Equipar(item);
    }
}

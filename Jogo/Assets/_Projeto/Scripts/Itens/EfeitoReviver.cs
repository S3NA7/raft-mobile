using UnityEngine;
namespace Jogo.Itens
{
    [CreateAssetMenu(menuName = "Jogo/Efeitos/Reviver")]
    public sealed class EfeitoReviver : EfeitoItem
    {
        [Range(0.01f, 1f)] public float fracaoVida = 0.5f;
        public override bool PodeAplicar(IUsuarioItem usuario, string item) => usuario.Caido;
        public override void Aplicar(IUsuarioItem usuario, string item) => usuario.Reviver(fracaoVida);
    }
}

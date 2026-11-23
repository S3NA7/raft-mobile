using UnityEngine;
namespace Jogo.Itens
{
    [CreateAssetMenu(menuName = "Jogo/Efeitos/Curar")]
    public sealed class EfeitoCurar : EfeitoItem
    {
        public float valor;
        public override bool PodeAplicar(IUsuarioItem usuario, string item) => !usuario.Caido && valor > 0f;
        public override void Aplicar(IUsuarioItem usuario, string item) => usuario.Curar(valor);
    }
}

using UnityEngine;
namespace Jogo.Itens
{
    [CreateAssetMenu(menuName = "Jogo/Efeitos/Aprender receita")]
    public sealed class EfeitoAprenderReceita : EfeitoItem
    {
        public string receita;
        public override bool PodeAplicar(IUsuarioItem usuario, string item) => !string.IsNullOrEmpty(receita) && !usuario.ConheceReceita(receita);
        public override void Aplicar(IUsuarioItem usuario, string item) => usuario.AprenderReceita(receita);
    }
}

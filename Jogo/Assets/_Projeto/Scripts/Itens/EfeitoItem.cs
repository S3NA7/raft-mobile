using UnityEngine;
namespace Jogo.Itens
{
    public interface IUsuarioItem
    {
        bool Caido { get; }
        bool PodeEquipar(string id);
        bool ConheceReceita(string id);
        void Nutrir(float fome, float sede);
        void Curar(float valor);
        void Reviver(float fracaoVida);
        void AprenderReceita(string id);
        void Equipar(string id);
        bool PodeAmpliarMochila(int espacos);
        void AmpliarMochila(int espacos);
    }
    public abstract class EfeitoItem : ScriptableObject
    {
        public virtual bool ConsomeItem => true;
        public abstract bool PodeAplicar(IUsuarioItem usuario, string item);
        public abstract void Aplicar(IUsuarioItem usuario, string item);
    }
}

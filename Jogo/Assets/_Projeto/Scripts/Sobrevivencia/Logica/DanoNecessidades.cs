using Jogo.Combate;
namespace Jogo.Sobrevivencia
{
    public static class DanoNecessidades
    {
        // A regra antiga cobra uma vez, mesmo com as duas necessidades zeradas.
        public static Dano Calcular(float fome, float sede, float porSegundo, float dt) =>
            new Dano((fome <= 0f || sede <= 0f) && dt > 0f ? porSegundo * dt : 0f,
                sede <= 0f ? TipoDano.Sede : TipoDano.Fome, Faccao.Neutro);
    }
}

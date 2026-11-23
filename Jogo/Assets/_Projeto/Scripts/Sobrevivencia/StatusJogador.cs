using Jogo.Combate;
using Jogo.Core;
using UnityEngine;

namespace Jogo.Sobrevivencia
{
    /// <summary>
    /// Fome e sede caem com o tempo. A barra pisca e aparece um aviso antes de começar
    /// o dano. Com fome ou sede zerada, a vida cai; com as duas acima de 50, ela volta.
    /// </summary>
    public class StatusJogador : MonoBehaviour
    {
        private bool avisouFome;
        private bool avisouSede;

        private void Update()
        {
            Partida partida = Partida.Instancia;
            if (partida == null) return;

            EstadoJogo estado = partida.Estado;
            Balanceamento b = Balanceamento.Atual;
            float dt = Time.deltaTime;
            if (PausaJogo.Pausado || dt <= 0f) return;

            if (partida.Invencivel)
            {
                // Menu de depuração: fica cheio de tudo.
                estado.fome = estado.sede = 100f;
                partida.RestaurarVidaJogador(Balanceamento.Atual.vidaMaximaJogador);
                return;
            }

            estado.fome = Mathf.Max(0f, estado.fome - b.fomePorMinuto / 60f * dt);
            // E4: o calor acelera a sede (sombra, chapéu e roupa térmica já descontados no SistemaCalor).
            estado.sede = Mathf.Max(0f, estado.sede - b.sedePorMinuto * Jogo.Mundo.SistemaCalor.MultiplicadorSede / 60f * dt);
            float danoCalor = Jogo.Mundo.SistemaCalor.DanoPorSegundo;
            if (danoCalor > 0f) partida.DanoNoJogador(new Dano(danoCalor * dt, TipoDano.Calor, Faccao.Neutro, "calor"));

            if (estado.fome <= 0f || estado.sede <= 0f)
            {
                partida.DanoNoJogador(DanoNecessidades.Calcular(estado.fome, estado.sede, b.danoSemComidaOuAgua, dt));
            }
            else if (estado.fome > 50f && estado.sede > 50f)
            {
                partida.CurarJogador(b.regeneracao * dt);
            }

            if (!avisouSede && estado.sede < b.avisoAbaixoDe)
            {
                avisouSede = true;
                partida.Avisar(Textos.T("aviso.sede"));
            }
            else if (estado.sede > b.avisoAbaixoDe + 10f)
            {
                avisouSede = false;
            }

            if (!avisouFome && estado.fome < b.avisoAbaixoDe)
            {
                avisouFome = true;
                partida.Avisar(Textos.T("aviso.fome"));
            }
            else if (estado.fome > b.avisoAbaixoDe + 10f)
            {
                avisouFome = false;
            }


        }
    }
}

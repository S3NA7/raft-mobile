using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Fases do atirador no convés (GDD 11.4, tier 2: pontos fixos, atiram e se abaixam).</summary>
    public enum FaseAtirador { Abaixado, Levantando, Mirando, Atirou, Abaixando, Morto }

    /// <summary>Tempos e mira do atirador (GDD 11.2: aviso justo antes do tiro).</summary>
    public struct ConfigAtirador
    {
        public float abaixadoMinimo;   // s escondido atrás da amurada
        public float abaixadoMaximo;
        public float levantar;         // s subindo (já pode levar tiro)
        public float mirar;            // s mirando com o brilho do cano (o aviso para o jogador)
        public float depoisDoTiro;     // s parado depois do tiro
        public float abaixar;          // s descendo
        public float chancePerto;      // chance de acertar a até distanciaPerto
        public float chanceLonge;      // chance de acertar a distanciaLonge
        public float distanciaPerto;
        public float distanciaLonge;
        public float dano;

        public static ConfigAtirador Padrao => new ConfigAtirador
        {
            abaixadoMinimo = 2.5f,
            abaixadoMaximo = 4.5f,
            levantar = 0.45f,
            mirar = 1.2f,
            depoisDoTiro = 0.5f,
            abaixar = 0.4f,
            chancePerto = 0.6f,
            chanceLonge = 0.2f,
            distanciaPerto = 20f,
            distanciaLonge = 60f,
            dano = 10f,
        };
    }

    /// <summary>
    /// Ciclo de um atirador pirata (E11), sem cena: abaixado → levanta → mira (aviso) → atira → abaixa.
    /// Só pode ser atingido exposto (levantando, mirando, depois do tiro, abaixando). O sorteio usa um
    /// gerador com semente para os testes e o save serem determinísticos.
    /// </summary>
    public struct LogicaAtiradorPirata
    {
        public FaseAtirador Fase { get; private set; }
        public float TempoNaFase { get; private set; }
        private float duracaoAbaixado;
        private uint semente;

        public LogicaAtiradorPirata(uint sementeInicial, float atrasoInicial)
        {
            semente = sementeInicial == 0u ? 0x9E3779B9u : sementeInicial;
            Fase = FaseAtirador.Abaixado;
            TempoNaFase = 0f;
            duracaoAbaixado = Mathf.Max(0f, atrasoInicial);
        }

        public bool Exposto => Fase == FaseAtirador.Levantando || Fase == FaseAtirador.Mirando ||
                               Fase == FaseAtirador.Atirou || Fase == FaseAtirador.Abaixando;
        public bool Vivo => Fase != FaseAtirador.Morto;

        /// <summary>0..1 do aviso de mira (para o brilho do cano crescer).</summary>
        public float ProgressoMira(in ConfigAtirador c) =>
            Fase == FaseAtirador.Mirando && c.mirar > 0f ? Mathf.Clamp01(TempoNaFase / c.mirar) : 0f;

        public void Morrer()
        {
            Fase = FaseAtirador.Morto;
            TempoNaFase = 0f;
        }

        /// <summary>
        /// Avança o tempo. Devolve true no quadro em que DISPARA (só se <paramref name="podeAtirar"/>, ex.: navio em
        /// combate e jogador à vista); <paramref name="acertou"/> diz se o tiro pega no jogador.
        /// </summary>
        public bool Avancar(float dt, bool podeAtirar, float distanciaJogador, in ConfigAtirador c, out bool acertou)
        {
            acertou = false;
            if (Fase == FaseAtirador.Morto || dt <= 0f) return false;
            TempoNaFase += dt;
            switch (Fase)
            {
                case FaseAtirador.Abaixado:
                    if (podeAtirar && TempoNaFase >= duracaoAbaixado) Trocar(FaseAtirador.Levantando);
                    return false;
                case FaseAtirador.Levantando:
                    if (TempoNaFase >= c.levantar) Trocar(FaseAtirador.Mirando);
                    return false;
                case FaseAtirador.Mirando:
                    if (!podeAtirar) { Trocar(FaseAtirador.Abaixando); return false; }
                    if (TempoNaFase < c.mirar) return false;
                    Trocar(FaseAtirador.Atirou);
                    acertou = Sortear() < ChanceDeAcerto(distanciaJogador, c);
                    return true;
                case FaseAtirador.Atirou:
                    if (TempoNaFase >= c.depoisDoTiro) Trocar(FaseAtirador.Abaixando);
                    return false;
                case FaseAtirador.Abaixando:
                    if (TempoNaFase >= c.abaixar)
                    {
                        Trocar(FaseAtirador.Abaixado);
                        duracaoAbaixado = Mathf.Lerp(c.abaixadoMinimo, c.abaixadoMaximo, Sortear());
                    }
                    return false;
            }
            return false;
        }

        /// <summary>Chance de acertar pela distância (perto 60%, longe 20%, linear no meio).</summary>
        public static float ChanceDeAcerto(float distancia, in ConfigAtirador c)
        {
            if (c.distanciaLonge <= c.distanciaPerto) return c.chancePerto;
            float t = Mathf.Clamp01((distancia - c.distanciaPerto) / (c.distanciaLonge - c.distanciaPerto));
            return Mathf.Lerp(c.chancePerto, c.chanceLonge, t);
        }

        private void Trocar(FaseAtirador nova)
        {
            Fase = nova;
            TempoNaFase = 0f;
        }

        // xorshift32: 0..1
        private float Sortear()
        {
            semente ^= semente << 13;
            semente ^= semente >> 17;
            semente ^= semente << 5;
            return (semente & 0xFFFFFF) / 16777216f;
        }
    }
}

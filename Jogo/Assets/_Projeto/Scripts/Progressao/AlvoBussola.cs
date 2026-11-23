using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Progressao
{
    /// <summary>Tipos de alvos exibidos na faixa da bússola (GDD seção 6).</summary>
    public enum TipoAlvoBussola
    {
        Ilha,
        Navio,
        Aviao,
        Drop,
    }

    /// <summary>Contrato leve para qualquer alvo do mundo aparecer na bússola (ilhas temáticas, navios, aviões, drops).</summary>
    public interface IAlvoBussola
    {
        TipoAlvoBussola Tipo { get; }
        Vector3 PosicaoMundo { get; }
        bool Ativo { get; }
        /// <summary>Maior prioridade aparece primeiro quando há mais de 3 alvos ativos.</summary>
        int Prioridade { get; }
    }

    /// <summary>
    /// Registro de alvos ativos da bússola (E2). A HUD lê esta lista sem alocar memória nem fazer Find.
    /// Nas próximas fases (E4, E7, E9), ilhas temáticas, aviões, drops e navios só se registram aqui.
    /// </summary>
    public static class RegistroBussola
    {
        private static readonly List<IAlvoBussola> alvos = new List<IAlvoBussola>(8);

        public static IReadOnlyList<IAlvoBussola> Alvos => alvos;

        public static void Registrar(IAlvoBussola alvo)
        {
            if (alvo == null || alvos.Contains(alvo)) return;
            alvos.Add(alvo);
        }

        public static void Remover(IAlvoBussola alvo)
        {
            if (alvo == null) return;
            alvos.Remove(alvo);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar() => alvos.Clear();
    }
}

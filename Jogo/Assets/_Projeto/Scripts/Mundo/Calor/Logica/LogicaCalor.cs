using System;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Proteções contra o calor que o jogador tem agora (GDD seção 9).</summary>
    [Flags]
    public enum ProtecaoCalor
    {
        Nenhuma = 0,
        Sombra = 1,
        Chapeu = 2,
        RoupaTermica = 4,
    }

    /// <summary>
    /// Conta pura do calor (E4, GDD seção 9): dado o nível (0 a 3) e as proteções, quanto a sede acelera
    /// e quanto dano por segundo o jogador toma. Sombra e chapéu baixam um nível cada (não abaixo de 0)
    /// e não protegem do dano do nível 3; só a roupa térmica tira esse dano.
    /// </summary>
    public static class LogicaCalor
    {
        public const int NivelMaximo = 3;

        /// <summary>Nível da zona com o sol do meio-dia somado (zonas abertas) e limitado a 0..3.</summary>
        public static int NivelDaZona(int nivelBase, bool esquentaAoMeioDia, float horaDoDia, CalorConfig config)
        {
            int nivel = nivelBase;
            if (esquentaAoMeioDia && horaDoDia >= config.inicioSolForte && horaDoDia <= config.fimSolForte) nivel++;
            return Mathf.Clamp(nivel, 0, NivelMaximo);
        }

        /// <summary>Nível que vale para o jogador depois das proteções de sombra e chapéu.</summary>
        public static int NivelEfetivo(int nivel, ProtecaoCalor protecao)
        {
            nivel = Mathf.Clamp(nivel, 0, NivelMaximo);
            if (nivel >= NivelMaximo) return nivel; // vulcão: só a roupa térmica resolve
            if ((protecao & ProtecaoCalor.Sombra) != 0) nivel--;
            if ((protecao & ProtecaoCalor.Chapeu) != 0) nivel--;
            return Mathf.Max(0, nivel);
        }

        public static float MultiplicadorSede(int nivel, ProtecaoCalor protecao, CalorConfig config)
        {
            int efetivo = NivelEfetivo(nivel, protecao);
            if (efetivo >= NivelMaximo && (protecao & ProtecaoCalor.RoupaTermica) != 0) return config.sedeComRoupaTermica;
            return Valor(config.multiplicadorSede, efetivo, 1f);
        }

        public static float DanoPorSegundo(int nivel, ProtecaoCalor protecao, CalorConfig config)
        {
            int efetivo = NivelEfetivo(nivel, protecao);
            if ((protecao & ProtecaoCalor.RoupaTermica) != 0 && efetivo >= NivelMaximo) return 0f;
            return Valor(config.danoPorSegundo, efetivo, 0f);
        }

        private static float Valor(float[] tabela, int indice, float padrao) =>
            tabela != null && indice >= 0 && indice < tabela.Length ? tabela[indice] : padrao;
    }
}

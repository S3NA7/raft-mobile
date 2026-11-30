using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Consultas por índice, sem listas temporárias.</summary>
    public static class RegistroJogadores
    {
        private static readonly List<IJogadorAlvo> jogadores = new List<IJogadorAlvo>(4);
        private static readonly IReadOnlyList<IJogadorAlvo> leitura = jogadores.AsReadOnly();
        public static IReadOnlyList<IJogadorAlvo> Todos => leitura;
        public static int Contar => jogadores.Count;
        public static IJogadorAlvo Local
        {
            get
            {
                for (int i = 0; i < jogadores.Count; i++)
                    if (Existe(jogadores[i]) && jogadores[i].Local) return jogadores[i];
                return null;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reiniciar() => jogadores.Clear();

        private static bool Existe(IJogadorAlvo alvo) =>
            alvo != null && (!(alvo is Object objeto) || objeto != null);

        public static void Registrar(IJogadorAlvo alvo)
        {
            if (!Existe(alvo)) return;
            // Um Id tem um dono; registrar de novo não troca o jogador em uso.
            for (int i = 0; i < jogadores.Count; i++)
            {
                if (ReferenceEquals(jogadores[i], alvo)) return;
                if (Existe(jogadores[i]) && jogadores[i].IdJogador == alvo.IdJogador) return;
            }
            jogadores.Add(alvo);
        }

        public static void Remover(IJogadorAlvo alvo)
        {
            for (int i = 0; i < jogadores.Count; i++)
                if (ReferenceEquals(jogadores[i], alvo)) { jogadores.RemoveAt(i); return; }
        }

        public static IJogadorAlvo PorId(int id)
        {
            for (int i = 0; i < jogadores.Count; i++)
                if (Existe(jogadores[i]) && jogadores[i].IdJogador == id) return jogadores[i];
            return null;
        }

        public static bool MaisPerto(Vector3 ponto, out IJogadorAlvo alvo, float alcance = float.PositiveInfinity)
        {
            alvo = null;
            if (float.IsNaN(alcance) || alcance < 0f) return false;
            float menor = alcance * alcance;
            for (int i = 0; i < jogadores.Count; i++)
            {
                IJogadorAlvo atual = jogadores[i];
                if (!Existe(atual) || !atual.Ativo || atual.Estado != EstadoJogadorAlvo.Vivo) continue;
                float distancia = (atual.Posicao - ponto).sqrMagnitude;
                if (distancia <= menor && (alvo == null || distancia < menor))
                { menor = distancia; alvo = atual; }
            }
            return alvo != null;
        }

        public static int VivosNaPlataforma(string id)
        {
            int quantidade = 0;
            for (int i = 0; i < jogadores.Count; i++)
            {
                IJogadorAlvo atual = jogadores[i];
                if (Existe(atual) && atual.Ativo && atual.Estado == EstadoJogadorAlvo.Vivo && atual.IdPlataforma == id)
                    quantidade++;
            }
            return quantidade;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>
    /// Pool de objetos (seção 7.5 do plano): em vez de criar e destruir o tempo todo, o objeto que
    /// sai de cena é desligado e guardado, e volta na próxima vez que alguém precisar de um igual.
    /// Cada tipo de objeto tem uma chave (ex.: o id do item, o nome do efeito ou do som).
    /// Serve para entulho agora e para partículas e sons quando eles chegarem.
    /// </summary>
    public class PoolObjetos
    {
        private readonly string nomeRaiz;
        private readonly Dictionary<string, Stack<GameObject>> livres = new Dictionary<string, Stack<GameObject>>();
        private Transform raiz;

        public PoolObjetos(string nomeRaiz)
        {
            this.nomeRaiz = nomeRaiz;
        }

        /// <summary>Quantos objetos desligados estão guardados com esta chave.</summary>
        public int Livres(string chave) => livres.TryGetValue(chave, out Stack<GameObject> pilha) ? pilha.Count : 0;

        /// <summary>
        /// Devolve um objeto guardado com esta chave, já ligado e solto na cena, ou null se não houver
        /// (aí quem chamou cria um novo).
        /// </summary>
        public GameObject TentarPegar(string chave)
        {
            ConferirCena();
            if (!livres.TryGetValue(chave, out Stack<GameObject> pilha)) return null;
            while (pilha.Count > 0)
            {
                GameObject objeto = pilha.Pop();
                if (objeto == null) continue; // destruído por fora: ignora
                objeto.transform.SetParent(null, false);
                objeto.SetActive(true);
                return objeto;
            }
            return null;
        }

        /// <summary>Desliga o objeto e guarda para reaproveitar.</summary>
        public void Devolver(string chave, GameObject objeto)
        {
            if (objeto == null) return;
            ConferirCena();
            if (raiz == null)
            {
                raiz = new GameObject(nomeRaiz).transform;
            }
            objeto.SetActive(false);
            objeto.transform.SetParent(raiz, false);
            if (!livres.TryGetValue(chave, out Stack<GameObject> pilha))
            {
                pilha = new Stack<GameObject>();
                livres[chave] = pilha;
            }
            pilha.Push(objeto);
        }

        /// <summary>A cena foi trocada/recarregada (a raiz sumiu junto): esquece os objetos antigos.</summary>
        private void ConferirCena()
        {
            if (raiz == null && livres.Count > 0) livres.Clear();
        }
    }
}

using System.Collections.Generic;
using Jogo.Core;
using Jogo.Itens;
using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>
    /// Decoração livre (V1-02): enfeites em qualquer ponto de um piso, com encaixe de 0,25 m e giro de 15°. Não têm
    /// colisor (a jangada balança todo quadro) e não dão XP: colocar e tirar devolve tudo, e viraria XP sem fim.
    /// </summary>
    public partial class Jangada
    {
        private readonly Dictionary<int, GameObject> decoracoes = new Dictionary<int, GameObject>();
        private readonly List<int> semApoio = new List<int>(16);

        /// <summary>Nome dos objetos de decoração na jangada (as provas contam por ele).</summary>
        public const string NomeDecoracao = "Decoracao livre";

        private void ReconstruirDecoracoes()
        {
            foreach (GameObject objeto in decoracoes.Values) if (objeto != null) Destroy(objeto);
            decoracoes.Clear();
            foreach (DecoracaoLivre decoracao in dados.decoracoes) MostrarDecoracao(decoracao);
        }

        private void MostrarDecoracao(DecoracaoLivre decoracao)
        {
            // Um tipo desconhecido (save de uma versão mais nova) fica guardado no save, só não aparece.
            if (decoracao == null || BancoDecoracoes.De(decoracao.tipo) == null) return;
            GameObject objeto = FabricaDecoracao.CriarModelo(decoracao.tipo, transform);
            objeto.name = NomeDecoracao; // fixo: com o id, criava texto novo a cada móvel
            objeto.transform.SetLocalPositionAndRotation(PosicaoDaDecoracao(decoracao.x, decoracao.andar, decoracao.z),
                Quaternion.Euler(0f, decoracao.giro, 0f));
            decoracoes[decoracao.id] = objeto;
        }

        /// <summary>Posição local, em cima do piso do andar.</summary>
        public Vector3 PosicaoDaDecoracao(float x, int andar, float z) =>
            new Vector3(x, PosicaoLocal(Vector2Int.zero, andar).y, z);

        public DecoracaoLivre Decoracao(int id)
        {
            List<DecoracaoLivre> lista = dados.decoracoes;
            for (int i = 0; i < lista.Count; i++) if (lista[i].id == id) return lista[i];
            return null;
        }

        /// <summary>Coloca se a regra deixar. Não cobra material (quem chama cobra antes).</summary>
        public DecoracaoLivre AdicionarDecoracao(string tipo, float x, int andar, float z, float giro)
        {
            if (BancoDecoracoes.De(tipo) == null) return null;
            x = LogicaDecoracao.Encaixar(x);
            z = LogicaDecoracao.Encaixar(z);
            if (LogicaDecoracao.Validar(Mapa, BancoDecoracoes.Medidas, tipo, x, andar, z, giro) != MotivoConstrucao.Pode) return null;
            var nova = new DecoracaoLivre { id = dados.NovoId(), tipo = tipo, x = x, andar = andar, z = z, giro = giro };
            dados.decoracoes.Add(nova);
            MostrarDecoracao(nova);
            Mudou?.Invoke();
            return nova;
        }

        /// <summary>Tira a decoração e devolve 100% do material.</summary>
        public bool RemoverDecoracao(int id)
        {
            if (!TirarDecoracao(id)) return false;
            Mudou?.Invoke();
            return true;
        }

        private bool TirarDecoracao(int id)
        {
            DecoracaoLivre decoracao = Decoracao(id);
            if (decoracao == null) return false;
            dados.decoracoes.Remove(decoracao);
            if (decoracoes.TryGetValue(id, out GameObject objeto))
            {
                if (objeto != null) Destroy(objeto);
                decoracoes.Remove(id);
            }
            Partida partida = Partida.Instancia;
            DecoracaoDefinicao definicao = BancoDecoracoes.De(decoracao.tipo);
            if (partida != null && definicao != null)
                foreach (Ingrediente ingrediente in definicao.custo) partida.Inventario.Adicionar(ingrediente.id, ingrediente.quantidade);
            return true;
        }

        /// <summary>Depois que um piso ou uma fundação sai: o que ficou sem apoio volta para o jogador.</summary>
        private void DerrubarDecoracoes()
        {
            if (dados.decoracoes.Count == 0) return;
            LogicaDecoracao.SemApoio(Mapa, BancoDecoracoes.Medidas, semApoio);
            for (int i = 0; i < semApoio.Count; i++) TirarDecoracao(semApoio[i]);
        }
    }
}

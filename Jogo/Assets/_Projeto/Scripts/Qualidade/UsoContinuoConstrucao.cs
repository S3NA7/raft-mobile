using Jogo.Construcao;
using Jogo.Core;
using Jogo.Jogador;
using UnityEngine;
using UnityEngine.UI;

namespace Jogo.Qualidade
{
    /// <summary>
    /// V1-02 (medir-lixo.ps1 -Construindo): modo construção aberto e a peça transparente na tela, trocando de peça,
    /// girando, mudando de modo, colocando e tirando um pilar e um móvel a cada roda.
    /// </summary>
    public class UsoContinuoConstrucao : UsoContinuo
    {
        private const string Movel = "deco_cadeira";
        private static readonly string[] Materiais = { "tabua", "plastico", "corda", "folha", "pedra" };

        private ConstrutorJogador construtor;
        private JogadorControle jogador;
        private int quadrosParaCongelar;
        private int pilaresColocados, pilaresTirados, moveisColocados, moveisTirados, pilarDaVez;

        public override string Resumo => $"MODO CONSTRUÇÃO SEM PARAR: {Toques} toques em {Rodadas} rodadas completas, " +
            $"{pilaresColocados} pilares colocados e {pilaresTirados} tirados, {moveisColocados} móveis colocados e {moveisTirados} tirados";

        public override bool UsouDeVerdade => pilaresColocados >= Rodadas && pilaresTirados >= Rodadas &&
            moveisColocados >= Rodadas && moveisTirados >= Rodadas;

        protected override string Montar()
        {
            construtor = FindAnyObjectByType<ConstrutorJogador>(FindObjectsInactive.Include);
            jogador = partida.Jogador as JogadorControle;
            if (construtor == null || jogador == null) return "faltou ConstrutorJogador ou JogadorControle";
            foreach (string id in Materiais) partida.Inventario.TentarAdicionar(id, 20);

            // No meio da jangada, olhando para o piso ~1,6 m à frente.
            jogador.Teleportar(jangada.transform.TransformPoint(new Vector3(0.75f, 0.1f, -0.75f)), jangada.transform.eulerAngles.y);
            quadrosParaCongelar = 5;
            Button confirmar = Botao("Confirmar");

            Juntar("Abrir a construção", () => { if (!hud.ConstrucaoAberta) hud.AlternarConstrucao(); });
            Tocar("Aba construir", "Aba construir");
            Tocar("Escolher fundação", "Cartao fundacao");
            Tocar("Escolher pilar", "Cartao pilar");
            Juntar("Colocar pilar", () =>
            {
                int antes = jangada.Dados.pecas.Count;
                confirmar.onClick.Invoke();
                if (jangada.Dados.pecas.Count <= antes) return;
                pilaresColocados++;
                pilarDaVez = jangada.Dados.pecas[jangada.Dados.pecas.Count - 1].id;
            });
            // A mira no chão não passa pelo pilar: ele sai pela mesma função que o modo Remover chama.
            Juntar("Tirar pilar", () => { if (jangada.RemoverPeca(pilarDaVez) > 0) pilaresTirados++; });
            Tocar("Escolher escada", "Cartao escada");
            Tocar("Girar 90°", "Girar");
            Tocar("Escolher parede", "Cartao parede");
            Tocar("Escolher baú", "Cartao " + BausDaJangada.Pequeno);
            Tocar("Escolher móvel", "Cartao " + Movel);
            Tocar("Girar 15°", "Girar");
            Juntar("Colocar móvel", () =>
            {
                int antes = jangada.Dados.decoracoes.Count;
                confirmar.onClick.Invoke();
                if (jangada.Dados.decoracoes.Count > antes) moveisColocados++;
            });
            Tocar("Aba remover", "Aba remover");
            Juntar("Tirar móvel", () =>
            {
                int antes = jangada.Dados.decoracoes.Count;
                confirmar.onClick.Invoke();
                if (jangada.Dados.decoracoes.Count < antes) moveisTirados++;
            });
            Tocar("Aba pintar", "Aba pintar");
            Tocar("Voltar a construir", "Aba construir");
            Juntar("Fechar a construção", () => { if (hud.ConstrucaoAberta) hud.AlternarConstrucao(); });
            return null;
        }

        private void LateUpdate()
        {
            if (jogador == null || quadrosParaCongelar < 0) return;
            if (quadrosParaCongelar-- > 0) return;
            jogador.enabled = false; // já em cima da jangada: a mira fica parada no mesmo ponto
            jogador.Cabeca.localRotation = Quaternion.Euler(45f, 0f, 0f);
        }
    }
}

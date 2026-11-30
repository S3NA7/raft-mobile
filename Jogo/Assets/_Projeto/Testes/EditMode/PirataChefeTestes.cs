using System;
using Jogo.Combate;
using Jogo.Core;
using Jogo.Qualidade;
using NUnit.Framework;
using UnityEngine;

namespace Jogo.Testes
{
    /// <summary>Testes EditMode da lógica pura do Pirata-Chefe (V2-04).</summary>
    public sealed class PirataChefeTestes
    {
        private static object alocacaoControle;

        private static ConfigPirataChefe ConfigSemEntrada()
        {
            ConfigPirataChefe c = ConfigPirataChefe.Padrao;
            c.duracaoEntrada = 0f;
            return c;
        }

        private static Dano DanoJogador(float valor, Vector3 direcao = default, TipoDano tipo = TipoDano.Corte) =>
            new Dano(valor, tipo, Faccao.Jogador, "jogador_teste", default, direcao);

        [Test]
        public void CicloGolpeCarregado_SempreSegueAvisoGolpeJanela_SemInverter()
        {
            ConfigPirataChefe c = ConfigPirataChefe.Padrao;
            var chefe = new LogicaPirataChefe(c, 123u);
            Assert.AreEqual(EstadoChefe.Entrada, chefe.Estado);
            Assert.IsTrue(chefe.EscudoAtivo);

            // Sem permissão de atacar, sai da entrada mas não inicia golpe.
            for (int i = 0; i < 60; i++)
            {
                Assert.IsFalse(chefe.Avancar(0.05f, 2f, false, out GolpeExecutadoChefe semGolpe));
                Assert.IsFalse(semGolpe.Valido);
            }
            Assert.AreEqual(EstadoChefe.Perseguindo, chefe.Estado);

            // Ao permitir atacar, percorre Aviso -> Golpe -> JanelaContraAtaque -> Perseguindo 3 vezes.
            int golpes = 0;
            EstadoChefe anterior = chefe.Estado;
            for (int i = 0; i < 900 && golpes < 3; i++)
            {
                bool avancou = chefe.Avancar(1f / 60f, 2f, true, out ResultadoAvancoChefe res);
                Assert.IsTrue(avancou);
                EstadoChefe atual = chefe.Estado;

                if (atual != anterior)
                {
                    if (anterior == EstadoChefe.Perseguindo) Assert.AreEqual(EstadoChefe.Aviso, atual);
                    else if (anterior == EstadoChefe.Aviso) Assert.IsTrue(atual == EstadoChefe.Golpe || atual == EstadoChefe.JanelaContraAtaque);
                    else if (anterior == EstadoChefe.Golpe) Assert.AreEqual(EstadoChefe.JanelaContraAtaque, atual);
                    else if (anterior == EstadoChefe.JanelaContraAtaque) Assert.AreEqual(EstadoChefe.Perseguindo, atual);
                    anterior = atual;
                }

                if (res.GolpeDisparado)
                {
                    Assert.AreEqual(1, res.golpesNoPasso);
                    Assert.IsTrue(res.golpe.Valido);
                    Assert.Greater(res.golpe.dano, 0f);
                    golpes++;
                }
            }
            Assert.AreEqual(3, golpes);

            // Passo único cobrindo aviso + golpe ainda dispara exatamente o golpe antes da janela.
            var salto = new LogicaPirataChefe(ConfigSemEntrada(), 55u);
            salto.Avancar(0.01f, 2f, true, out _);
            Assert.AreEqual(EstadoChefe.Aviso, salto.Estado);
            float durAviso = ConfigSemEntrada().ConfigDoGolpe(salto.GolpeAtual).duracaoAviso;
            float durGolpe = ConfigSemEntrada().ConfigDoGolpe(salto.GolpeAtual).duracaoGolpe;
            salto.Avancar(durAviso + durGolpe + 0.05f, 2f, true, out ResultadoAvancoChefe passoLongo);
            Assert.AreEqual(1, passoLongo.golpesNoPasso);
            Assert.IsTrue(passoLongo.entrouEmJanela);
            Assert.AreEqual(EstadoChefe.JanelaContraAtaque, salto.Estado);
        }

        [Test]
        public void Escudo_BloqueiaPelaFrente_EAbreNaJanelaENoFlanco()
        {
            ConfigPirataChefe c = ConfigSemEntrada();
            var chefe = new LogicaPirataChefe(c, 10u);
            Vector3 frente = Vector3.forward;
            Vector3 pos = Vector3.zero;

            // Golpe vindo exatamente da frente (direcao = Vector3.back indo de encontro ao chefe).
            Assert.AreEqual(ResultadoDanoChefe.BloqueadoEscudo,
                chefe.ReceberDano(DanoJogador(40f, Vector3.back), frente, pos));
            Assert.AreEqual(1d, chefe.FracaoVida, 1e-9);

            // Golpe lateral ainda dentro do cone de 120° (±60°, ex.: 45°).
            Vector3 ataque45 = -(Quaternion.Euler(0f, 45f, 0f) * frente);
            Assert.AreEqual(ResultadoDanoChefe.BloqueadoEscudo,
                chefe.ReceberDano(DanoJogador(40f, ataque45), frente, pos));
            Assert.AreEqual(1d, chefe.FracaoVida, 1e-9);

            // Golpe fora do cone do escudo (90° lateral e 180° pelas costas) acerta.
            Vector3 ataqueLateral = Vector3.left;
            Assert.AreEqual(ResultadoDanoChefe.Acertou,
                chefe.ReceberDano(DanoJogador(50f, ataqueLateral), frente, pos));
            Assert.AreEqual(c.vidaBase - 50f, chefe.VidaAtual, 0.01f);

            // Dano aliado (Faccao.Piratas) é sempre barrado.
            var fogoAmigo = new Dano(100f, TipoDano.Impacto, Faccao.Piratas, "canhao_aliado", pos, Vector3.forward);
            Assert.AreEqual(ResultadoDanoChefe.Ignorado, chefe.ReceberDano(fogoAmigo, frente, pos));

            // Avança até a janela de contra-ataque: agora o escudo abre pela frente.
            for (int i = 0; i < 200 && chefe.Estado != EstadoChefe.JanelaContraAtaque; i++)
                chefe.Avancar(0.05f, 2f, true, out _);
            Assert.AreEqual(EstadoChefe.JanelaContraAtaque, chefe.Estado);
            Assert.IsFalse(chefe.EscudoAtivo);
            Assert.Greater(chefe.ProgressoJanela, 0f);

            float antesJanela = chefe.VidaAtual;
            Assert.AreEqual(ResultadoDanoChefe.Acertou,
                chefe.ReceberDano(DanoJogador(40f, Vector3.back), frente, pos));
            Assert.AreEqual(antesJanela - 40f * c.multiplicadorDanoJanela, chefe.VidaAtual, 0.01f);

            // Fogo amigo continua barrado na janela.
            Assert.AreEqual(ResultadoDanoChefe.Ignorado, chefe.ReceberDano(fogoAmigo, frente, pos));
        }

        [Test]
        public void EscolhaGolpe_DependeDaDistancia_SemRepetirMaisDeDoisSeguidos_EDeterministica()
        {
            ConfigPirataChefe c = ConfigSemEntrada();

            // Perto (1.5 m): apenas CortePesado ou VarreduraEscudo, nunca mais que 2 seguidos.
            var perto = new LogicaPirataChefe(c, 777u);
            int golpesPerto = 0;
            GolpePirataChefe ultimo = GolpePirataChefe.Nenhum;
            int seguidos = 0;
            for (int i = 0; i < 6000 && golpesPerto < 30; i++)
            {
                if (perto.Avancar(0.05f, 1.5f, true, out GolpeExecutadoChefe g))
                {
                    Assert.IsTrue(g.golpe == GolpePirataChefe.CortePesado || g.golpe == GolpePirataChefe.VarreduraEscudo,
                        "golpe longo escolhido a curta distância: " + g.golpe);
                    seguidos = g.golpe == ultimo ? seguidos + 1 : 1;
                    ultimo = g.golpe;
                    Assert.LessOrEqual(seguidos, 2);
                    golpesPerto++;
                }
            }
            Assert.AreEqual(30, golpesPerto);

            // Longe (7.0 m): apenas Investida ou SaltoImpacto, nunca mais que 2 seguidos.
            var longe = new LogicaPirataChefe(c, 777u);
            int golpesLonge = 0;
            ultimo = GolpePirataChefe.Nenhum;
            seguidos = 0;
            for (int i = 0; i < 8000 && golpesLonge < 30; i++)
            {
                if (longe.Avancar(0.05f, 7f, true, out GolpeExecutadoChefe g))
                {
                    Assert.IsTrue(g.golpe == GolpePirataChefe.Investida || g.golpe == GolpePirataChefe.SaltoImpacto,
                        "golpe curto escolhido à distância: " + g.golpe);
                    seguidos = g.golpe == ultimo ? seguidos + 1 : 1;
                    ultimo = g.golpe;
                    Assert.LessOrEqual(seguidos, 2);
                    golpesLonge++;
                }
            }
            Assert.AreEqual(30, golpesLonge);

            // Fora de alcance (15 m), distância negativa ou NaN não escolhe golpe.
            var fora = new LogicaPirataChefe(c, 777u);
            for (int i = 0; i < 40; i++)
            {
                fora.Avancar(0.05f, 15f, true, out _);
                Assert.AreEqual(EstadoChefe.Perseguindo, fora.Estado);
                fora.Avancar(0.05f, -2f, true, out _);
                Assert.AreEqual(EstadoChefe.Perseguindo, fora.Estado);
                fora.Avancar(0.05f, float.NaN, true, out _);
                Assert.AreEqual(EstadoChefe.Perseguindo, fora.Estado);
            }

            // Semente igual → mesma sequência; semente diferente → diverge.
            var a = new LogicaPirataChefe(c, 2026u);
            var b = new LogicaPirataChefe(c, 2026u);
            var d = new LogicaPirataChefe(c, 9999u);
            bool divergiu = false;
            int comparados = 0;
            for (int i = 0; i < 4000 && comparados < 20; i++)
            {
                bool aa = a.Avancar(0.05f, 3.3f, true, out GolpeExecutadoChefe ga);
                bool bb = b.Avancar(0.05f, 3.3f, true, out GolpeExecutadoChefe gb);
                bool dd = d.Avancar(0.05f, 3.3f, true, out GolpeExecutadoChefe gd);
                Assert.AreEqual(aa, bb);
                if (aa)
                {
                    Assert.AreEqual(ga.golpe, gb.golpe);
                    if (!dd || gd.golpe != ga.golpe) divergiu = true;
                    comparados++;
                }
            }
            Assert.AreEqual(20, comparados);
            Assert.IsTrue(divergiu);

            // Caso que barra: com só 1 golpe na faixa, não pode repetir uma 3ª vez seguida.
            ConfigPirataChefe unico = ConfigSemEntrada();
            unico.cortePesado.habilitado = true;
            unico.varreduraEscudo.habilitado = false;
            unico.investida.habilitado = false;
            unico.saltoImpacto.habilitado = false;
            var travado = new LogicaPirataChefe(unico, 1u);
            int disparados = 0;
            for (int i = 0; i < 500; i++)
            {
                if (travado.Avancar(0.05f, 1.5f, true, out _)) disparados++;
            }
            Assert.AreEqual(2, disparados, "após 2 seguidos do único golpe possível, barra a 3ª repetição");
            Assert.AreEqual(EstadoChefe.Perseguindo, travado.Estado);
        }

        [Test]
        public void FaseAgressiva_DisparaUmaUnicaVezComPoucaVida_EAumentaRitmoEDano()
        {
            ConfigPirataChefe c = ConfigSemEntrada();
            var chefe = new LogicaPirataChefe(c, 12u);

            // Acima de 50%: não entra na fase agressiva.
            Assert.AreEqual(ResultadoDanoChefe.Acertou, chefe.ReceberDano(DanoJogador(c.vidaBase * 0.4f), false));
            Assert.IsFalse(chefe.FaseAgressiva);
            Assert.IsFalse(chefe.FaseAgressivaAtivada);
            Assert.IsFalse(chefe.ConsumirEntrouFaseAgressiva());

            // Cruzando para <= 50%: ativa uma única vez.
            Assert.AreEqual(ResultadoDanoChefe.Acertou, chefe.ReceberDano(DanoJogador(c.vidaBase * 0.2f), false));
            Assert.IsTrue(chefe.FaseAgressiva);
            Assert.IsTrue(chefe.FaseAgressivaAtivada);
            Assert.IsTrue(chefe.ConsumirEntrouFaseAgressiva());
            Assert.IsFalse(chefe.ConsumirEntrouFaseAgressiva());

            // Novo dano abaixo do limiar não dispara a transição de novo.
            Assert.AreEqual(ResultadoDanoChefe.Acertou, chefe.ReceberDano(DanoJogador(c.vidaBase * 0.1f), false));
            Assert.IsFalse(chefe.ConsumirEntrouFaseAgressiva());

            // Verifica dano aumentado e aviso mais rápido na fase agressiva.
            chefe.Avancar(0.01f, 2f, true, out _);
            Assert.AreEqual(EstadoChefe.Aviso, chefe.Estado);
            ConfigGolpeChefe gCfg = c.ConfigDoGolpe(chefe.GolpeAtual);
            GolpeExecutadoChefe golpeAgressivo = default;
            float tempoAviso = 0f;
            for (int i = 0; i < 200 && !golpeAgressivo.Valido; i++)
            {
                chefe.Avancar(0.01f, 2f, true, out golpeAgressivo);
                tempoAviso += 0.01f;
            }
            Assert.IsTrue(golpeAgressivo.Valido);
            Assert.IsTrue(golpeAgressivo.faseAgressiva);
            Assert.AreEqual(gCfg.dano * c.multiplicadorDanoAgressivo, golpeAgressivo.dano, 0.01f);
            Assert.LessOrEqual(tempoAviso, gCfg.duracaoAviso * c.multiplicadorAvisoAgressivo + 0.02f);

            // Morte direta a partir de 100% não entra em fase agressiva.
            var oneHit = new LogicaPirataChefe(c, 12u);
            Assert.AreEqual(ResultadoDanoChefe.Morreu, oneHit.ReceberDano(DanoJogador(c.vidaBase * 2f), false));
            Assert.IsFalse(oneHit.FaseAgressiva);
            Assert.IsFalse(oneHit.ConsumirEntrouFaseAgressiva());
        }

        [Test]
        public void Dano_InterrompeSomenteQuandoRegraPermite()
        {
            ConfigPirataChefe c = ConfigSemEntrada();
            c.cortePesado.duracaoAviso = 1.2f;
            c.varreduraEscudo.duracaoAviso = 1.2f;
            c.danoParaInterromper = 80f;
            c.recargaInterrupcao = 6f;

            // 1. Dano em Perseguindo não interrompe por padrão.
            var chefe = new LogicaPirataChefe(c, 5u);
            Assert.AreEqual(ResultadoDanoChefe.Acertou, chefe.ReceberDano(DanoJogador(100f), false));
            Assert.AreEqual(EstadoChefe.Perseguindo, chefe.Estado);

            // 2. Entra em Aviso: dano bloqueado pelo escudo não acumula nem interrompe.
            chefe.Avancar(0.05f, 2f, true, out _);
            Assert.AreEqual(EstadoChefe.Aviso, chefe.Estado);
            Assert.AreEqual(ResultadoDanoChefe.BloqueadoEscudo, chefe.ReceberDano(DanoJogador(200f), true));
            Assert.AreEqual(EstadoChefe.Aviso, chefe.Estado);

            // 3. Dano abaixo do limiar não interrompe.
            Assert.AreEqual(ResultadoDanoChefe.Acertou, chefe.ReceberDano(DanoJogador(50f), false));
            Assert.AreEqual(EstadoChefe.Aviso, chefe.Estado);

            // 4. Dano acumulado atinge limiar (50 + 35 >= 80) durante Aviso: interrompe e abre escudo.
            Assert.AreEqual(ResultadoDanoChefe.Interrompeu, chefe.ReceberDano(DanoJogador(35f), false));
            Assert.AreEqual(EstadoChefe.Atordoado, chefe.Estado);
            Assert.AreEqual(GolpePirataChefe.Nenhum, chefe.GolpeAtual);
            Assert.IsFalse(chefe.EscudoAtivo);

            // Avança até sair do atordoamento (1,5 s) e vencer a recarga (1,2 s): o golpe cancelado NÃO é disparado.
            for (int i = 0; i < 60; i++)
            {
                Assert.IsFalse(chefe.Avancar(0.05f, 2f, false, out _));
            }
            Assert.AreEqual(EstadoChefe.Perseguindo, chefe.Estado);

            // 5. Durante recargaInterrupcao (antes de 6s), mesmo 100 de dano no Aviso NÃO interrompe.
            chefe.Avancar(0.05f, 2f, true, out _);
            Assert.AreEqual(EstadoChefe.Aviso, chefe.Estado);
            Assert.AreEqual(ResultadoDanoChefe.Acertou, chefe.ReceberDano(DanoJogador(100f), false));
            Assert.AreEqual(EstadoChefe.Aviso, chefe.Estado);

            // Após vencer recargaInterrupcao, volta a interromper no próximo Aviso.
            for (int i = 0; i < 140; i++) chefe.Avancar(0.05f, 2f, false, out _);
            chefe.Avancar(0.05f, 2f, true, out _);
            Assert.AreEqual(EstadoChefe.Aviso, chefe.Estado);
            Assert.AreEqual(ResultadoDanoChefe.Interrompeu, chefe.ReceberDano(DanoJogador(100f), false));
            Assert.AreEqual(EstadoChefe.Atordoado, chefe.Estado);

            // 6. Durante Golpe (armadura), mesmo com recarga vencida, dano alto NÃO interrompe.
            var chefeGolpe = new LogicaPirataChefe(c, 5u);
            chefeGolpe.Avancar(0.05f, 2f, true, out _);
            while (chefeGolpe.Estado == EstadoChefe.Aviso)
                chefeGolpe.Avancar(0.05f, 2f, true, out _);
            Assert.AreEqual(EstadoChefe.Golpe, chefeGolpe.Estado);
            Assert.AreEqual(ResultadoDanoChefe.Acertou, chefeGolpe.ReceberDano(DanoJogador(200f), false));
            Assert.AreEqual(EstadoChefe.Golpe, chefeGolpe.Estado);
        }

        [Test]
        public void Morte_CancelaAvisoEImpedeGolpesEDanosPosteriores()
        {
            ConfigPirataChefe c = ConfigSemEntrada();
            var chefe = new LogicaPirataChefe(c, 33u);
            chefe.Avancar(0.05f, 2f, true, out _);
            Assert.AreEqual(EstadoChefe.Aviso, chefe.Estado);

            Assert.AreEqual(ResultadoDanoChefe.Morreu, chefe.ReceberDano(DanoJogador(c.vidaBase), false));
            Assert.IsFalse(chefe.Vivo);
            Assert.AreEqual(EstadoChefe.Morto, chefe.Estado);
            Assert.AreEqual(GolpePirataChefe.Nenhum, chefe.GolpeAtual);
            Assert.IsFalse(chefe.EscudoAtivo);
            Assert.AreEqual(0f, chefe.VidaAtual);
            Assert.AreEqual(0d, chefe.FracaoVida);

            // Avançar depois da morte nunca dispara golpe nem sai de Morto.
            for (int i = 0; i < 100; i++)
            {
                Assert.IsFalse(chefe.Avancar(0.1f, 2f, true, out GolpeExecutadoChefe golpe));
                Assert.IsFalse(golpe.Valido);
                Assert.AreEqual(EstadoChefe.Morto, chefe.Estado);
            }

            Assert.AreEqual(ResultadoDanoChefe.Ignorado, chefe.ReceberDano(DanoJogador(50f), false));
        }

        [Test]
        public void EscalaCoop_PreservaFracaoVida_EntradaOuSaidaNaoCuraNemMata()
        {
            ConfigPirataChefe c = ConfigSemEntrada();
            c.vidaBase = 500f;
            var escala = new EscalaCoop { doisJogadores = 1.5f, tresJogadores = 2f, quatroJogadores = 2.5f };

            var chefe = new LogicaPirataChefe(c, 1u, escala, 1);
            Assert.AreEqual(500f, chefe.VidaMaxima, 1e-3f);
            Assert.AreEqual(ResultadoDanoChefe.Acertou, chefe.ReceberDano(DanoJogador(250f), false));
            double fracao50 = chefe.FracaoVida;
            Assert.AreEqual(0.5d, fracao50, 1e-6d);

            // Entram 3 amigos (1 → 4 jogadores): vida máxima 1250, fração continua 0.5, vida atual 625.
            chefe.AtualizarJogadores(escala, 4);
            Assert.AreEqual(1250f, chefe.VidaMaxima, 1e-3f);
            Assert.AreEqual(fracao50, chefe.FracaoVida, 1e-12d);
            Assert.AreEqual(625f, chefe.VidaAtual, 1e-3f);
            Assert.IsTrue(chefe.Vivo);

            // Leva mais 500 de dano (500 / 1250 = 0.4 → sobra 0.1).
            Assert.AreEqual(ResultadoDanoChefe.Acertou, chefe.ReceberDano(DanoJogador(500f), false));
            double fracao10 = chefe.FracaoVida;
            Assert.AreEqual(0.1d, fracao10, 1e-6d);

            // Amigos saem (4 → 1 jogador): vida máxima 500, fração continua 0.1, vida atual 50 (não mata nem cura).
            chefe.AtualizarJogadores(escala, 1);
            Assert.AreEqual(500f, chefe.VidaMaxima, 1e-3f);
            Assert.AreEqual(fracao10, chefe.FracaoVida, 1e-12d);
            Assert.AreEqual(50f, chefe.VidaAtual, 1e-3f);
            Assert.IsTrue(chefe.Vivo);

            // Escalas inválidas não curam nem matam.
            float[] invalidas = { 0f, -1f, float.NaN, float.PositiveInfinity };
            for (int i = 0; i < invalidas.Length; i++)
            {
                chefe.AtualizarJogadores(new EscalaCoop { quatroJogadores = invalidas[i] }, 4);
                Assert.AreEqual(500f, chefe.VidaMaxima, 1e-3f);
                Assert.AreEqual(fracao10, chefe.FracaoVida, 1e-12d);
                Assert.IsTrue(chefe.Vivo);
            }

            // Escalas extremas mantêm vida finita e viva sem zerar por arredondamento.
            var extremo = new LogicaPirataChefe(c, 1u, escala, 1, 1e-30d);
            extremo.AtualizarJogadores(new EscalaCoop { quatroJogadores = float.MaxValue }, 4);
            Assert.AreEqual(float.MaxValue, extremo.VidaMaxima);
            Assert.IsFalse(float.IsInfinity(extremo.VidaAtual));
            extremo.AtualizarJogadores(new EscalaCoop { quatroJogadores = float.Epsilon }, 4);
            Assert.Greater(extremo.VidaAtual, 0f);
            Assert.IsTrue(extremo.Vivo);

            // Morto continua morto ao mudar número de jogadores.
            chefe.Matar();
            chefe.AtualizarJogadores(escala, 4);
            Assert.IsFalse(chefe.Vivo);
            Assert.AreEqual(0f, chefe.VidaAtual);
        }

        [Test]
        public void Determinismo_30FpsE60FpsProduzemMesmoResultado()
        {
            ConfigPirataChefe c = ConfigPirataChefe.Padrao;
            var a30 = new LogicaPirataChefe(c, 4242u);
            var b60 = new LogicaPirataChefe(c, 4242u);

            int golpes30 = 0;
            int golpes60 = 0;
            float somaDano30 = 0f;
            float somaDano60 = 0f;

            const int segundos = 20;
            for (int s = 0; s < segundos; s++)
            {
                if (s == 10)
                {
                    a30.ReceberDano(DanoJogador(c.vidaBase * 0.6f), false);
                    b60.ReceberDano(DanoJogador(c.vidaBase * 0.6f), false);
                }

                for (int f = 0; f < 30; f++)
                {
                    if (a30.Avancar(1f / 30f, 3.3f, true, out GolpeExecutadoChefe g30))
                    {
                        golpes30++;
                        somaDano30 += g30.dano;
                    }
                }

                for (int f = 0; f < 60; f++)
                {
                    if (b60.Avancar(1f / 60f, 3.3f, true, out GolpeExecutadoChefe g60))
                    {
                        golpes60++;
                        somaDano60 += g60.dano;
                    }
                }
            }

            Assert.Greater(golpes30, 3);
            Assert.AreEqual(golpes30, golpes60);
            Assert.AreEqual(somaDano30, somaDano60, 1e-3f);
            Assert.AreEqual(a30.Estado, b60.Estado);
            Assert.AreEqual(a30.GolpeAtual, b60.GolpeAtual);
            Assert.AreEqual(a30.UltimoGolpe, b60.UltimoGolpe);
            Assert.AreEqual(a30.RepeticoesSeguidas, b60.RepeticoesSeguidas);
            Assert.AreEqual(a30.FaseAgressiva, b60.FaseAgressiva);
            Assert.AreEqual(a30.EscudoAtivo, b60.EscudoAtivo);
            Assert.AreEqual(a30.TempoNaFase, b60.TempoNaFase, 1e-4f);
        }

        [Test]
        public void DtInvalidoOuEnorme_ConfigInvalidaEDefault_NaoQuebramNada()
        {
            ConfigPirataChefe c = ConfigPirataChefe.Padrao;
            var chefe = new LogicaPirataChefe(c, 9u);

            float[] dtsInvalidos = { 0f, -0.5f, float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            for (int i = 0; i < dtsInvalidos.Length; i++)
            {
                Assert.IsFalse(chefe.Avancar(dtsInvalidos[i], 2f, true, out _));
                Assert.AreEqual(EstadoChefe.Entrada, chefe.Estado);
                Assert.IsFalse(float.IsNaN(chefe.TempoNaFase));
            }

            // dt enorme é limitado e mantém invariantes válidos sem travar nem virar NaN.
            Assert.IsTrue(chefe.Avancar(1e9f, 2f, true, out ResultadoAvancoChefe enorme));
            Assert.GreaterOrEqual(enorme.golpesNoPasso, 1);
            Assert.IsFalse(float.IsNaN(chefe.TempoNaFase));
            Assert.IsFalse(float.IsInfinity(chefe.TempoNaFase));
            Assert.IsTrue(chefe.Vivo);

            Assert.IsTrue(chefe.Avancar(float.MaxValue, 2f, true, out _));
            Assert.IsFalse(float.IsNaN(chefe.TempoNaFase));

            // Dano inválido e vetores NaN são barrados sem quebrar.
            Assert.AreEqual(ResultadoDanoChefe.Ignorado, chefe.ReceberDano(DanoJogador(0f), false));
            Assert.AreEqual(ResultadoDanoChefe.Ignorado, chefe.ReceberDano(DanoJogador(-10f), false));
            Assert.AreEqual(ResultadoDanoChefe.Ignorado, chefe.ReceberDano(DanoJogador(float.NaN), false));
            Assert.AreEqual(ResultadoDanoChefe.Ignorado, chefe.ReceberDano(DanoJogador(float.PositiveInfinity), false));
            Assert.IsFalse(chefe.AtaqueVemPelaFrente(new Vector3(float.NaN, 0f, 1f), Vector3.zero, DanoJogador(10f, Vector3.back)));

            // Default struct seguro.
            LogicaPirataChefe vazio = default;
            Assert.IsFalse(vazio.Vivo);
            Assert.IsFalse(vazio.EscudoAtivo);
            Assert.IsFalse(vazio.Avancar(0.1f, 2f, true, out _));
            Assert.AreEqual(ResultadoDanoChefe.Ignorado, vazio.ReceberDano(DanoJogador(20f), false));

            // Configuração inválida barra na construção.
            ConfigPirataChefe invalida = ConfigPirataChefe.Padrao;
            invalida.vidaBase = 0f;
            Assert.IsFalse(invalida.Valida);
            Assert.Throws<ArgumentException>(() => new LogicaPirataChefe(invalida, 1u));
        }

        [Test]
        public void OperacoesAquecidas_ZeroAlocacaoPorQuadro()
        {
            ConfigPirataChefe c = ConfigSemEntrada();
            var escala = new EscalaCoop { doisJogadores = 1.5f, tresJogadores = 2f, quatroJogadores = 2.5f };
            var chefe = new LogicaPirataChefe(c, 505u, escala, 1);
            Dano danoFrente = DanoJogador(10f, Vector3.back);
            Dano danoCostas = DanoJogador(1f, Vector3.forward);
            Vector3 frente = Vector3.forward;
            Vector3 pos = Vector3.zero;

            Action exercitar = () =>
            {
                for (int i = 0; i < 60; i++)
                {
                    chefe.Avancar(1f / 60f, 3.3f, true, out ResultadoAvancoChefe _);
                    chefe.ReceberDano(danoFrente, frente, pos);
                    chefe.ReceberDano(danoCostas, frente, pos);
                    chefe.AtualizarJogadores(escala, (i & 3) + 1);
                    chefe.ConsumirEntrouFaseAgressiva();
                }
            };
            Action controle = () => alocacaoControle = new object();

            // Aquece a mesma ação antes de medir (regra do ContadorLixo no Mono do editor).
            exercitar();
            ContadorLixo.Alocacoes(controle);

            int alocacoes = ContadorLixo.Alocacoes(exercitar);
            Assert.That(alocacoes, Is.Zero);
            Assert.That(ContadorLixo.Alocacoes(controle), Is.GreaterThan(0));
        }
    }
}

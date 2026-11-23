using System.Collections.Generic;
using Jogo.Core;
using NUnit.Framework;

namespace Jogo.Testes
{
    /// <summary>
    /// Testes EditMode da fase E9 (lógica pura, sem cena):
    /// - Regras do diretor para piratas (nível 6, intervalo 15–25 min, máx. 1 navio, nunca avião durante combate);
    /// - Restauração dos pontos fracos e baús a partir de DadosNavio;
    /// - Tabela de loot do tier 1 (blueprint do canhão só no 1º navio e pistas de mapa sem duplicar).
    /// </summary>
    public class NavioPirataE9Testes
    {
        [Test]
        public void DiretorPiratas_Intervalo15a25Minutos_ENivelMinimo6()
        {
            Assert.AreEqual(6, LogicaDiretorPiratas.NivelMinimoTier1);
            Assert.AreEqual(15d * 60d, LogicaDiretorPiratas.IntervaloMinimo, 1e-6);
            Assert.AreEqual(25d * 60d, LogicaDiretorPiratas.IntervaloMaximo, 1e-6);
            Assert.AreEqual(100d + 15d * 60d, LogicaDiretorPiratas.ProximoNavio(100d, 0f), 1e-6);
            Assert.AreEqual(100d + 25d * 60d, LogicaDiretorPiratas.ProximoNavio(100d, 1f), 1e-6);
            Assert.AreEqual(100d + 20d * 60d, LogicaDiretorPiratas.ProximoNavio(100d, 0.5f), 1e-6);
        }

        [Test]
        public void DiretorPiratas_RespeitaNivel6_MaximoUmNavio_EHorario()
        {
            // Abaixo do nível 6: não lança.
            Assert.IsFalse(LogicaDiretorPiratas.PodeLancarNavio(true, 5, 500d, 100d, false, out _));
            // Sem desbloqueio: não lança.
            Assert.IsFalse(LogicaDiretorPiratas.PodeLancarNavio(false, 6, 500d, 100d, false, out _));
            // Ainda não chegou a hora: não lança.
            Assert.IsFalse(LogicaDiretorPiratas.PodeLancarNavio(true, 6, 50d, 100d, false, out _));
            // Já existe 1 navio ativo: bloqueia e adia (máximo 1 navio).
            Assert.IsFalse(LogicaDiretorPiratas.PodeLancarNavio(true, 6, 500d, 100d, true, out double adiar));
            Assert.AreEqual(500d + LogicaDiretorPiratas.AdiamentoSeOcupado, adiar, 1e-6);
            // Liberado, nível 6+, na hora, sem outro navio: lança!
            Assert.IsTrue(LogicaDiretorPiratas.PodeLancarNavio(true, 6, 500d, 100d, false, out _));
        }

        [Test]
        public void DiretorPiratas_NuncaAviaoDuranteCombatePirata()
        {
            Assert.IsTrue(LogicaDiretorPiratas.EmCombatePirata(true, EstadoNavio.Avistado));
            Assert.IsTrue(LogicaDiretorPiratas.EmCombatePirata(true, EstadoNavio.Aproximando));
            Assert.IsTrue(LogicaDiretorPiratas.EmCombatePirata(true, EstadoNavio.Combate));
            Assert.IsFalse(LogicaDiretorPiratas.EmCombatePirata(true, EstadoNavio.Rendido));
            Assert.IsFalse(LogicaDiretorPiratas.EmCombatePirata(true, EstadoNavio.Abordavel));
            Assert.IsFalse(LogicaDiretorPiratas.EmCombatePirata(false, EstadoNavio.Combate));

            bool combate = LogicaDiretorPiratas.EmCombatePirata(true, EstadoNavio.Combate);
            Assert.IsFalse(LogicaDiretorEncontros.PodeLancarAviao(true, 1000d, 900d, false, combate, out double adiar));
            Assert.AreEqual(1000d + LogicaDiretorEncontros.AdiamentoSeOcupado, adiar, 1e-6);

            bool aposRendicao = LogicaDiretorPiratas.EmCombatePirata(true, EstadoNavio.Abordavel);
            Assert.IsTrue(LogicaDiretorEncontros.PodeLancarAviao(true, 1000d, 900d, false, aposRendicao, out _));
        }

        [Test]
        public void RestauracaoPontosFracos_ApartirDeDadosNavio_PreservaDanosEValoresPadrao()
        {
            var dados = new DadosNavio
            {
                tier = 1,
                estado = "Combate",
                vidaPontosFracos = new List<float> { 0f, 65f, 120f, 0f },
                bausSaqueados = new List<string> { "bau" },
            };

            var restauradas = new float[LogicaPontosFracosNavio.QuantidadeSlots(2)];
            LogicaPontosFracosNavio.RestaurarVidas(dados.vidaPontosFracos, 2, 120f, 160f, 110f, restauradas);

            Assert.AreEqual(0f, restauradas[0], 1e-5);
            Assert.AreEqual(65f, restauradas[1], 1e-5);
            Assert.AreEqual(120f, restauradas[2], 1e-5);
            Assert.AreEqual(0f, restauradas[3], 1e-5);

            PontosFracosNavio resumo = LogicaPontosFracosNavio.Resumir(restauradas, 2);
            Assert.AreEqual(2, resumo.canhoesTotal);
            Assert.AreEqual(1, resumo.canhoesVivos);
            Assert.IsTrue(resumo.mastroInteiro);
            Assert.IsFalse(resumo.lemeInteiro);
            Assert.IsFalse(LogicaNavioPirata.Rendeu(in resumo));
            Assert.IsTrue(LogicaNavioPirata.SoAndaEmCirculo(in resumo));
            Assert.AreEqual(EstadoNavio.Combate, LogicaPontosFracosNavio.ParsearEstado(dados.estado));
            Assert.IsTrue(LogicaPontosFracosNavio.ContainerJaSaqueado(dados.bausSaqueados, "bau"));
            Assert.IsFalse(LogicaPontosFracosNavio.ContainerJaSaqueado(dados.bausSaqueados, "barril"));
        }

        [Test]
        public void RestauracaoPontosFracos_SaveIncompletoOuInvalido_UsaVidaMaximaELimita()
        {
            var dados = new DadosNavio
            {
                estado = "Invalido",
                vidaPontosFracos = new List<float> { -15f, float.NaN, 999f }, // falta o leme
            };

            var restauradas = new float[LogicaPontosFracosNavio.QuantidadeSlots(2)];
            LogicaPontosFracosNavio.RestaurarVidas(dados.vidaPontosFracos, 2, 120f, 160f, 110f, restauradas);

            Assert.AreEqual(0f, restauradas[0], 1e-5, "negativo vira 0");
            Assert.AreEqual(120f, restauradas[1], 1e-5, "NaN volta à vida máxima");
            Assert.AreEqual(160f, restauradas[2], 1e-5, "acima do máximo é limitado");
            Assert.AreEqual(110f, restauradas[3], 1e-5, "slot ausente usa vida máxima");
            Assert.AreEqual(EstadoNavio.Aproximando, LogicaPontosFracosNavio.ParsearEstado(dados.estado));
        }

        [Test]
        public void LootTier1_BlueprintCanhaoSoNoPrimeiroNavio_EMapaSemDuplicar()
        {
            EntradaLoot[] tabela = LogicaLootNavio.CriarTabelaPadraoTier1();
            Assert.IsNotEmpty(tabela);

            var itens = new List<PilhaItem>(8);

            // 1º navio (não conhece receita do canhão ainda): baú principal entrega o blueprint.
            ResultadoSaqueNavio primeiro = LogicaLootNavio.RolarContainer(
                tabela, 6, 4242, ehBauPrincipal: true, jaConheceBlueprint: false,
                LogicaLootNavio.IdReceitaCanhao, chanceMapa: 1f, pistasJaRegistradas: null, itens);

            Assert.IsTrue(primeiro.aprendeuBlueprint);
            Assert.AreEqual("canhao", primeiro.idReceitaBlueprint);
            Assert.AreEqual(LogicaLootNavio.PistasMapaTier1[0], primeiro.idPistaMapa);
            Assert.Greater(itens.Count, 0);

            // Barril/caixote no 1º navio: nunca dá blueprint nem mapa.
            ResultadoSaqueNavio barril = LogicaLootNavio.RolarContainer(
                tabela, 6, 4243, ehBauPrincipal: false, jaConheceBlueprint: false,
                LogicaLootNavio.IdReceitaCanhao, chanceMapa: 1f, pistasJaRegistradas: null, itens);

            Assert.IsFalse(barril.aprendeuBlueprint);
            Assert.IsNull(barril.idPistaMapa);

            // 2º navio (já conhece a receita do canhão): não entrega blueprint de novo e pega a próxima pista.
            var estado = new EstadoJogo();
            Assert.IsTrue(LogicaLootNavio.RegistrarPistaNoEstado(estado, primeiro.idPistaMapa));
            Assert.IsFalse(LogicaLootNavio.RegistrarPistaNoEstado(estado, primeiro.idPistaMapa), "não duplica pista");

            ResultadoSaqueNavio segundo = LogicaLootNavio.RolarContainer(
                tabela, 6, 9999, ehBauPrincipal: true, jaConheceBlueprint: true,
                LogicaLootNavio.IdReceitaCanhao, chanceMapa: 1f, LogicaLootNavio.PistasRegistradas(estado), itens);

            Assert.IsFalse(segundo.aprendeuBlueprint, "blueprint do canhão só no 1º navio");
            Assert.AreEqual(LogicaLootNavio.PistasMapaTier1[1], segundo.idPistaMapa);
        }
    }
}

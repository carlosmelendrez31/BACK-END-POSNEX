using Posnex.Api.Infrastructure;

namespace Posnex.UnitTests.Avisos;

[TestFixture]
public class ConfiguracionDeAvisosTests
{
    [TestCase("https://front-end-posnex.vercel.app", true)]
    [TestCase("http://localhost:4200", false)]
    [TestCase(null, false)]
    public void Los_avisos_del_navegador_exigen_una_web_https(string? web, bool activos)
    {
        var opciones = new PushOptions { PublicWebUrl = web, WebPushPublicKey = "publica", WebPushPrivateKey = "privada" };

        Assert.That(opciones.WebPushEnabled, Is.EqualTo(activos));
    }

    [Test]
    public void Sin_llave_privada_no_se_envian_avisos_del_navegador()
    {
        var opciones = new PushOptions { PublicWebUrl = "https://posnex.example", WebPushPublicKey = "publica" };

        Assert.That(opciones.WebPushEnabled, Is.False);
    }

    [TestCase("", false)]
    [TestCase("{\"type\":\"service_account\"}", true)]
    public void Firebase_se_activa_solo_con_la_cuenta_de_servicio(string cuenta, bool activo)
    {
        Assert.That(new PushOptions { FirebaseServiceAccountJson = cuenta }.FirebaseEnabled, Is.EqualTo(activo));
    }
}

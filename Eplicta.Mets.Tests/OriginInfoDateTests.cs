using System;
using System.Xml;
using Eplicta.Mets.Entities;
using FluentAssertions;
using Xunit;

namespace Eplicta.Mets.Tests;

public class OriginInfoDateTests
{
    private const string ModsNs = "http://www.loc.gov/mods/v3";
    private static readonly DateTime Captured = new(2026, 8, 28, 13, 21, 5, DateTimeKind.Utc);
    private static readonly DateTime Issued = new(2026, 3, 14, 9, 30, 0, DateTimeKind.Utc);

    private static XmlDocument Render(MetsData.ModsSectionData mods)
    {
        var metsData = new Builder()
            .SetModsSection(mods)
            .AddAltRecord(new MetsData.AltRecord())
            .AddAltRecord(new MetsData.AltRecord())
            .AddAltRecord(new MetsData.AltRecord())
            .AddMetsAttributes([new MetsData.MetsAttribute { Name = MetsData.EMetsAttributeName.ObjId, Value = string.Empty }])
            .AddFile(new DataFileSource { Data = [] })
            .Build();
        return new Renderer(metsData).Render(DateTime.MinValue);
    }

    private static MetsData.ModsSectionData Mods(DateTime? dateIssued, DateTime? dateCaptured, string publisher = null)
    {
        return new MetsData.ModsSectionData
        {
            Identifier = "test-identifier",
            Url = new Uri("http://example.com/doc"),
            ModsTitle = "Test document",
            DateIssued = dateIssued,
            DateCaptured = dateCaptured,
            Publisher = publisher
        };
    }

    private static XmlNode Select(XmlDocument document, string xpath)
    {
        var namespaces = new XmlNamespaceManager(document.NameTable);
        namespaces.AddNamespace("mods", ModsNs);
        return document.SelectSingleNode(xpath, namespaces);
    }

    [Fact]
    public void Render_WhenBothDatesAreKnown_ShouldWriteBoth()
    {
        var document = Render(Mods(Issued, Captured));

        Select(document, "//mods:originInfo/mods:dateIssued").InnerText.Should().Be("2026-03-14T09:30:00Z");
        Select(document, "//mods:originInfo/mods:dateCaptured").InnerText.Should().Be("2026-08-28T13:21:05Z");
    }

    [Fact]
    public void Render_WhenNoDateAndNoPublisherIsKnown_ShouldLeaveOutOriginInfo()
    {
        var document = Render(Mods(null, null));

        Select(document, "//mods:originInfo").Should().BeNull("an empty originInfo says nothing");
    }

    [Fact]
    public void Render_WhenOnlyTheCaptureDateIsKnown_ShouldValidateAgainstFgsPubl()
    {
        var document = Render(Mods(null, Captured, "Publisher"));

        var result = new MetsValidator().Validate(document, ModsVersion.ModsFgsPubl_1_0, MetsSchema.Default);

        result.Should().BeEmpty("FGS-PUBL 1.0 lets originInfo carry dateCaptured without dateIssued");
    }

    [Fact]
    public void Render_WhenOnlyTheCaptureDateIsKnown_ShouldWriteItAsDateCapturedAndNoDateIssued()
    {
        var document = Render(Mods(null, Captured));

        Select(document, "//mods:dateIssued").Should().BeNull("a collect date is not a publish date");
        Select(document, "//mods:originInfo/mods:dateCaptured").InnerText.Should().Be("2026-08-28T13:21:05Z");
        Select(document, "//mods:originInfo/mods:dateCaptured/@encoding").Value.Should().Be("w3cdtf");
    }

    [Fact]
    public void Render_WhenOnlyThePublishDateIsKnown_ShouldWriteDateIssuedAsBefore()
    {
        var document = Render(Mods(Issued, null));

        Select(document, "//mods:originInfo/mods:dateIssued").InnerText.Should().Be("2026-03-14T09:30:00Z");
        Select(document, "//mods:dateCaptured").Should().BeNull();
    }
}

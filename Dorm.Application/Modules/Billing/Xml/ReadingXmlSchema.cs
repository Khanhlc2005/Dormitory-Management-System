using System.Xml;
using System.Xml.Schema;

namespace Dorm.Application.Modules.Billing.Xml;

/// <summary>
/// XSD UtilityReadings da bien dich san (singleton). File XSD nhung trong Dorm.Api (D-39),
/// Program.cs doc resource va tao 1 lan luc khoi dong.
/// </summary>
public sealed class ReadingXmlSchema
{
    public const string Namespace = "urn:ssi05:utility-readings:v1";

    public XmlSchemaSet Set { get; }

    private ReadingXmlSchema(XmlSchemaSet set) => Set = set;

    public static ReadingXmlSchema Load(Stream xsd)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        using var reader = XmlReader.Create(xsd, settings);
        var set = new XmlSchemaSet { XmlResolver = null };
        set.Add(Namespace, reader);
        set.Compile();
        return new ReadingXmlSchema(set);
    }
}

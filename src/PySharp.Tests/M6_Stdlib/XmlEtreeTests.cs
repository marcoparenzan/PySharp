// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

namespace PySharp.Tests.M6_Stdlib;

/// <summary>xml.etree.ElementTree (course notebooks, item 1.3): parse, namespaces, ElementPath, build and serialize.</summary>
public class XmlEtreeTests
{
    private static string Run(string body) => Py.Run(body).TrimEnd('\n');

    private const string Doc = """
        import xml.etree.ElementTree as ET
        B2 = '<Msg xmlns="http://www.mesa.org/xml/B2MML" id="m1"><Req><ID>PO-7</ID><Qty unit="pcs">12</Qty></Req><Req><ID>PO-8</ID></Req><Equip><EquipmentID>L3</EquipmentID></Equip></Msg>'
        ns = {"b": "http://www.mesa.org/xml/B2MML"}
        r = ET.fromstring(B2)
        """;

    [Fact]
    public void Namespaced_find_findtext_findall_and_attributes()
        => Assert.Equal("{http://www.mesa.org/xml/B2MML}Msg m1\nPO-7 L3 12 pcs\n['PO-7', 'PO-8'] 2\nPO-8 True", Run(Doc + "\n" + """
            print(r.tag, r.get("id"))
            print(r.find("b:Req/b:ID", ns).text, r.find(".//b:EquipmentID", ns).text, r.findtext("b:Req/b:Qty", namespaces=ns), r.find(".//b:Qty", ns).attrib["unit"])
            print([e.text for e in r.findall("b:Req/b:ID", ns)], len(r.findall("b:Req", ns)))
            print(r.findall("b:Req", ns)[1].find("b:ID", ns).text, r.find("b:Nope", ns) is None)
            """));

    [Fact]
    public void Predicates_wildcards_and_iteration()
        => Assert.Equal("PO-8 ['ID', 'Qty', 'ID', 'EquipmentID'] 2\nPO-712PO-8L3", Run(Doc + "\n" + """
            print(r.find("b:Req[2]/b:ID", ns).text, [e.tag.split("}")[1] for e in r.iter() if len(e) == 0], len(list(r.iter("{http://www.mesa.org/xml/B2MML}ID"))))
            print("".join(t.strip() for t in r.itertext()))
            """));

    [Fact]
    public void Parse_errors_raise_ParseError_and_dtd_is_refused()
        => Assert.Equal("ParseError ParseError", Run("""
            import xml.etree.ElementTree as ET
            out = []
            for bad in ["<a><b></a>", "<!DOCTYPE a [<!ENTITY x 'y'>]><a>&x;</a>"]:
                try:
                    ET.fromstring(bad)
                except ET.ParseError:
                    out.append("ParseError")
            print(*out)
            """));

    [Fact]
    public void Build_and_serialize_with_text_tail_and_escaping()
        => Assert.Equal("<a k=\"v&amp;\"><b>1 &lt; 2</b>tail<c /></a>", Run("""
            import xml.etree.ElementTree as ET
            a = ET.Element("a", k="v&")
            b = ET.SubElement(a, "b"); b.text = "1 < 2"; b.tail = "tail"
            ET.SubElement(a, "c")
            print(ET.tostring(a, encoding="unicode"))
            """));

    [Fact]
    public void Text_and_tail_are_kept_in_mixed_content()
        => Assert.Equal("'x ' 'y' ' z'", Run("""
            import xml.etree.ElementTree as ET
            e = ET.fromstring("<p>x <i>y</i> z</p>")
            print(repr(e.text), repr(e[0].text), repr(e[0].tail))
            """));
}

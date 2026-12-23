// Copyright (c) 2026 Marco Parenzan
//
// Licensed under the MIT License. See the LICENSE file in the project
// root for full license information.

using System.Xml;
using PySharpLib.Runtime;

namespace PySharpLib.Modules;

/// <summary>xml.etree.ElementTree: the common subset (parse from string/file, Element tree with find/findall/findtext/iter,
/// namespaces as <c>{uri}local</c>, ElementPath steps and predicates, tostring/write). The XML tokenizing is .NET's
/// <see cref="XmlReader"/> (exposed as the private module <c>_pysharp_xmlparse</c>); Element and ElementTree are
/// pure Python (<see cref="Source"/>). DTDs are refused, so there is no entity expansion. Added for the Utopia Forge
/// course notebooks (NB4 reads a B2MML document); see ScienceSharp docs/COURSE-NOTEBOOKS-TODO.md item 1.3.</summary>
public static class XmlEtreeModule
{
    /// <summary>The private parser module: <c>parse(text) -> (tag, attrib, text, tail, children)</c> nested tuples.</summary>
    public static PyModule CreateParser()
    {
        var m = new PyModule("_pysharp_xmlparse");
        m.Dict["parse"] = new PyBuiltinFunction("parse", (_, a, _) =>
        {
            try { return Parse((string)a[0]); }
            catch (XmlException e) { throw PyErr.ValueError($"{e.Message} (line {e.LineNumber}, column {e.LinePosition})"); }
        });
        return m;
    }

    private sealed class Node
    {
        public string Tag = "";
        public PyDict Attrib = new();
        public System.Text.StringBuilder? Text;
        public readonly List<Node> Children = new();
        public System.Text.StringBuilder? Tail;
    }

    private static object Parse(string text)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            IgnoreWhitespace = false,
            XmlResolver = null,
        };
        using var reader = XmlReader.Create(new StringReader(text), settings);
        var stack = new Stack<Node>();
        Node? root = null;
        Node? lastClosed = null;
        while (reader.Read())
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element:
                {
                    var n = new Node { Tag = QName(reader.NamespaceURI, reader.LocalName) };
                    bool empty = reader.IsEmptyElement;
                    if (reader.HasAttributes)
                        while (reader.MoveToNextAttribute())
                        {
                            if (reader.NamespaceURI == "http://www.w3.org/2000/xmlns/") continue; // namespace declarations are not attributes
                            n.Attrib[QName(reader.NamespaceURI, reader.LocalName)] = reader.Value;
                        }
                    reader.MoveToElement();
                    if (stack.Count > 0) stack.Peek().Children.Add(n); else root = n;
                    lastClosed = null;
                    if (empty) lastClosed = n; else stack.Push(n);
                    break;
                }
                case XmlNodeType.EndElement:
                    lastClosed = stack.Pop();
                    break;
                case XmlNodeType.Text:
                case XmlNodeType.CDATA:
                case XmlNodeType.Whitespace:
                case XmlNodeType.SignificantWhitespace:
                    if (stack.Count == 0) break; // outside the root element
                    if (lastClosed is not null) (lastClosed.Tail ??= new()).Append(reader.Value);
                    else (stack.Peek().Text ??= new()).Append(reader.Value);
                    break;
            }
        }
        if (root is null) throw PyErr.ValueError("no element found");
        return ToTuple(root);
    }

    private static string QName(string ns, string local) => ns.Length == 0 ? local : "{" + ns + "}" + local;

    private static object ToTuple(Node n) => new PyTuple(new object[]
    {
        n.Tag, n.Attrib,
        n.Text is null ? PyNone.Instance : n.Text.ToString(),
        n.Tail is null ? PyNone.Instance : n.Tail.ToString(),
        new PyList(n.Children.Select(ToTuple).ToList()),
    });

    /// <summary>Python part of the module.</summary>
    public const string Source = """
import _pysharp_xmlparse as _p

class ParseError(SyntaxError):
    pass

def _split_path(path):
    # Split on "/" outside {namespace} braces; "//" becomes an empty step.
    steps = []
    cur = ""
    depth = 0
    for ch in path:
        if ch == "{":
            depth += 1
        elif ch == "}":
            depth -= 1
        if ch == "/" and depth == 0:
            steps.append(cur)
            cur = ""
        else:
            cur += ch
    steps.append(cur)
    return steps

def _expand(tag, namespaces):
    if namespaces and ":" in tag and not tag.startswith("{"):
        prefix, local = tag.split(":", 1)
        if prefix in namespaces:
            return "{" + namespaces[prefix] + "}" + local
        raise SyntaxError("prefix %r not found in prefix map" % prefix)
    return tag

def _tag_matches(el_tag, want):
    if not isinstance(el_tag, str):
        return False
    if want == "*":
        return True
    if want.startswith("{*}"):
        return el_tag == want[3:] or el_tag.endswith("}" + want[3:])
    if want.startswith("{") and want.endswith("}*"):
        return el_tag.startswith(want[:-1])
    return el_tag == want

def _split_predicates(step):
    # "tag[@a='v'][2]" -> ("tag", ["@a='v'", "2"])
    preds = []
    i = step.find("[")
    if i < 0:
        return step, preds
    head = step[:i]
    rest = step[i:]
    while rest:
        if not rest.startswith("["):
            raise SyntaxError("invalid predicate")
        j = rest.find("]")
        if j < 0:
            raise SyntaxError("unclosed predicate")
        preds.append(rest[1:j])
        rest = rest[j + 1:]
    return head, preds

def _unquote(v):
    if len(v) >= 2 and v[0] == v[-1] and v[0] in "'\"":
        return v[1:-1]
    return v

def _apply_predicates(found, preds, namespaces):
    for p in preds:
        p = p.strip()
        if p.startswith("@"):
            body = p[1:]
            if "=" in body:
                name, val = body.split("=", 1)
                name = _expand(name.strip(), namespaces)
                val = _unquote(val.strip())
                found = [e for e in found if e.get(name) == val]
            else:
                name = _expand(body.strip(), namespaces)
                found = [e for e in found if e.get(name) is not None]
        elif p.isdigit():
            n = int(p)
            found = [found[n - 1]] if 0 < n <= len(found) else []
        elif p == "last()":
            found = [found[-1]] if found else []
        elif p.startswith("last()-"):
            n = int(p[7:])
            found = [found[-1 - n]] if 0 <= n < len(found) else []
        elif "=" in p:
            name, val = p.split("=", 1)
            name = _expand(name.strip(), namespaces)
            val = _unquote(val.strip())
            found = [e for e in found if any(c.text == val for c in e if _tag_matches(c.tag, name))]
        else:
            name = _expand(p, namespaces)
            found = [e for e in found if any(_tag_matches(c.tag, name) for c in e)]
    return found

def _iterfind(root, path, namespaces):
    if path[:1] == "/":
        raise SyntaxError("cannot use absolute path on element")
    steps = _split_path(path)
    current = [root]
    descend = False
    for step in steps:
        if step == "":
            descend = True
            continue
        if step == ".":
            continue
        if step == "..":
            raise SyntaxError("'..' is not supported by this ElementTree")
        head, preds = _split_predicates(step)
        want = _expand(head, namespaces)
        nxt = []
        for el in current:
            pool = list(el.iter())[1:] if descend else list(el)
            matched = [c for c in pool if _tag_matches(c.tag, want)]
            matched = _apply_predicates(matched, preds, namespaces)
            nxt.extend(matched)
        current = nxt
        descend = False
    return current

class Element:
    def __init__(self, tag, attrib=None, **extra):
        self.tag = tag
        self.attrib = dict(attrib) if attrib else {}
        self.attrib.update(extra)
        self.text = None
        self.tail = None
        self._children = []

    def __repr__(self):
        return "<Element %r at 0x%x>" % (self.tag, id(self))

    def __len__(self):
        return len(self._children)

    def __bool__(self):
        return len(self._children) != 0

    def __getitem__(self, i):
        return self._children[i]

    def __setitem__(self, i, el):
        self._children[i] = el

    def __delitem__(self, i):
        del self._children[i]

    def __iter__(self):
        return iter(self._children)

    def append(self, el):
        self._children.append(el)

    def extend(self, els):
        for e in els:
            self._children.append(e)

    def insert(self, i, el):
        self._children.insert(i, el)

    def remove(self, el):
        self._children.remove(el)

    def clear(self):
        self.attrib = {}
        self.text = None
        self.tail = None
        self._children = []

    def makeelement(self, tag, attrib):
        return Element(tag, attrib)

    def get(self, key, default=None):
        return self.attrib.get(key, default)

    def set(self, key, value):
        self.attrib[key] = value

    def keys(self):
        return self.attrib.keys()

    def items(self):
        return self.attrib.items()

    def iter(self, tag=None):
        if tag is None or _tag_matches(self.tag, tag):
            yield self
        for c in self._children:
            for e in c.iter(tag):
                yield e

    def itertext(self):
        if self.text:
            yield self.text
        for c in self._children:
            for t in c.itertext():
                yield t
            if c.tail:
                yield c.tail

    def iterfind(self, path, namespaces=None):
        return iter(_iterfind(self, path, namespaces))

    def findall(self, path, namespaces=None):
        return _iterfind(self, path, namespaces)

    def find(self, path, namespaces=None):
        found = _iterfind(self, path, namespaces)
        return found[0] if found else None

    def findtext(self, path, default=None, namespaces=None):
        el = self.find(path, namespaces)
        if el is None:
            return default
        return el.text or ""

def SubElement(parent, tag, attrib=None, **extra):
    el = Element(tag, attrib, **extra)
    parent.append(el)
    return el

def _build(t):
    tag, attrib, text, tail, children = t
    el = Element(tag, attrib)
    el.text = text
    el.tail = tail
    for c in children:
        el._children.append(_build(c))
    return el

def fromstring(text):
    if isinstance(text, bytes):
        text = text.decode("utf-8")
    try:
        t = _p.parse(text)
    except ValueError as e:
        raise ParseError(str(e))
    return _build(t)

XML = fromstring

def _escape(s, attr=False):
    s = s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
    if attr:
        s = s.replace('"', "&quot;").replace("\n", "&#10;")
    return s

def _serialize(el, out, nsmap):
    tag = el.tag
    if tag.startswith("{"):
        uri, local = tag[1:].split("}", 1)
        prefix = nsmap.setdefault(uri, "ns%d" % len(nsmap))
        name = prefix + ":" + local
    else:
        name = tag
    out.append("<" + name)
    for k, v in el.attrib.items():
        if k.startswith("{"):
            uri, local = k[1:].split("}", 1)
            k = nsmap.setdefault(uri, "ns%d" % len(nsmap)) + ":" + local
        out.append(' %s="%s"' % (k, _escape(v, True)))
    if len(el) == 0 and not el.text:
        out.append(" />")
    else:
        out.append(">")
        if el.text:
            out.append(_escape(el.text))
        for c in el:
            _serialize(c, out, nsmap)
            if c.tail:
                out.append(_escape(c.tail))
        out.append("</" + name + ">")

def tostring(element, encoding=None, method=None):
    nsmap = {}
    out = []
    _serialize(element, out, nsmap)
    # namespace declarations on the root, for the prefixes the walk allocated
    decl = "".join(' xmlns:%s="%s"' % (p, u) for u, p in nsmap.items())
    s = "".join(out)
    if decl:
        end = 1
        while s[end] not in " >/":
            end += 1
        s = s[:end] + decl + s[end:]
    if encoding is None or encoding == "us-ascii" or encoding == "utf-8":
        return s.encode("utf-8")
    return s

def dump(element):
    print(tostring(element, encoding="unicode"))

class ElementTree:
    def __init__(self, element=None, file=None):
        self._root = element
        if file is not None:
            self.parse(file)

    def getroot(self):
        return self._root

    def parse(self, source):
        if isinstance(source, str):
            with open(source, encoding="utf-8") as f:
                self._root = fromstring(f.read())
        else:
            data = source.read()
            self._root = fromstring(data)
        return self._root

    def iter(self, tag=None):
        return self._root.iter(tag)

    def find(self, path, namespaces=None):
        return self._root.find(path, namespaces)

    def findall(self, path, namespaces=None):
        return self._root.findall(path, namespaces)

    def findtext(self, path, default=None, namespaces=None):
        return self._root.findtext(path, default, namespaces)

    def write(self, file, encoding=None, xml_declaration=None):
        data = tostring(self._root, encoding="unicode")
        if xml_declaration:
            data = '<?xml version="1.0" encoding="utf-8"?>\n' + data
        with open(file, "w", encoding="utf-8") as f:
            f.write(data)

def parse(source):
    return ElementTree(file=source)

def indent(tree, space="  ", level=0):
    root = tree.getroot() if isinstance(tree, ElementTree) else tree
    def _ind(el, lvl):
        pad = "\n" + space * lvl
        if len(el):
            if not el.text or not el.text.strip():
                el.text = pad + space
            last = None
            for c in el:
                _ind(c, lvl + 1)
                if not c.tail or not c.tail.strip():
                    c.tail = pad + space
                last = c
            if last is not None and (not last.tail or not last.tail.strip()):
                last.tail = pad
    _ind(root, level)
""";
}

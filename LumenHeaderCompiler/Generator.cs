using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace demiur;

internal class Generator {
    public Generator(GeneratorConfig cfg) {
        m_Config = cfg;
    }

    public GeneratorConfig m_Config { get; private set; }

    public string GetName() { return m_Config.name; }

    public List<string> Generate() {

        return m_Config.contents["file"];

    }

}
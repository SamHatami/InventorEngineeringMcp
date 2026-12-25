using System.ComponentModel;
using System.Text.Json;
using ModelContextProtocol.Server;

[McpServerToolType]
internal sealed class MechanicalTools
{
    [McpServerTool(Name="block_properties",ReadOnly=true,OpenWorld=false)]
    [Description("Analytical check for a uniform solid cuboid, origin at a corner. Positive dimensions in mm, density in kg/m³. Returns cm³, cm², kg and centroid in mm. No host required.")]
    public string Block(double xMm, double yMm, double zMm, double densityKgM3)
    {
        Validate(xMm,yMm,zMm,densityKgM3);
        var volumeCm3 = xMm*yMm*zMm/1000;
        return JsonSerializer.Serialize(new {fixture="M1", volumeCm3,
            areaCm2=2*(xMm*yMm+xMm*zMm+yMm*zMm)/100,
            massKg=volumeCm3*densityKgM3/1_000_000,
            centroidMm=new[]{xMm/2,yMm/2,zMm/2}});
    }

    [McpServerTool(Name="cube_interference",ReadOnly=true,OpenWorld=false)]
    [Description("Analytical common volume for two identical axis-aligned cubes in mm. Offsets are signed translations from the first cube to the second. Touching has zero volume. No CAD tolerance applied.")]
    public string Cubes(double sideMm, double dxMm, double dyMm = 0, double dzMm = 0)
    {
        Validate(sideMm);
        double Overlap(double distance) => Math.Max(0,sideMm - Math.Abs(distance));
        var volume = Overlap(dxMm)*Overlap(dyMm)*Overlap(dzMm)/1000;
        var max = Math.Max(Math.Abs(dxMm),Math.Max(Math.Abs(dyMm),Math.Abs(dzMm)));
        return JsonSerializer.Serialize(new {fixture="M2",volumeCm3=volume,
            state=max > sideMm ? "separate" : max == sideMm ? "touching" : "overlap"});
    }

    private static void Validate(params double[] values)
    {
        if (values.Any(v=>!double.IsFinite(v) || v<=0 || v>1e9))
            throw new ArgumentOutOfRangeException(nameof(values),"Use positive finite values up to 1e9.");
    }
}

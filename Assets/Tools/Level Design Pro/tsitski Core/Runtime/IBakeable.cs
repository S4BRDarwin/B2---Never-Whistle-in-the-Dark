namespace Tsitski.Core {
    // A generator that can be baked into its plain mesh (its component removed, the mesh and any cuts kept). Baking a
    // cutter also bakes every IBakeable generator it cuts, since a live generator rebuilds without the deleted cutter.
    public interface IBakeable {
    }
}

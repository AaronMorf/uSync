
using Umbraco.Cms.Core.Models;

using uSync.Core.Serialization;

namespace uSync.Core.Tracking.Impliment
{
    public class MemberTracker : ContentBaseTracker<IMember>, ISyncTracker<IMember>
    {
        public MemberTracker(SyncSerializerCollection serializers)
            : base(serializers)
        { }
    }
}

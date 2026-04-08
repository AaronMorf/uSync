using System.Collections.Generic;

using Umbraco.Cms.Core.Models;

using uSync.Core.Serialization;

namespace uSync.Core.Tracking.Impliment;

public class PublicAccessTracker : SyncXmlTrackAndMerger<PublicAccessEntry>, ISyncTracker<PublicAccessEntry>
{
    public PublicAccessTracker(SyncSerializerCollection serializers) : base(serializers)
    {
    }
}
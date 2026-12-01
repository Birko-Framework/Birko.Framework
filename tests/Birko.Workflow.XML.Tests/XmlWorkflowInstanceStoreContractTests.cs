using System;
using System.Threading.Tasks;
using Birko.Configuration;
using Birko.Data.XML.Stores;
using Birko.Tests.Shared;
using Birko.Tests.Shared.Workflow;
using Birko.Workflow.Core;
using Birko.Workflow.XML.Models;
using Xunit.Abstractions;

namespace Birko.Workflow.XML.Tests;

/// <summary>TASK-446 — the shared <see cref="WorkflowInstanceStoreContract"/> on the XML store, offline.</summary>
public sealed class XmlWorkflowInstanceStoreContractTests : WorkflowInstanceStoreContract, IDisposable
{
    private readonly string _dir = TestTempDirectory.Create("birko-wf-xml");
    private Settings Settings => new() { Location = _dir, Name = "workflow-instances" };

    public XmlWorkflowInstanceStoreContractTests(ITestOutputHelper output) : base(output) { }

    public void Dispose() => TestTempDirectory.Delete(_dir);

    protected override bool Ready() => true;

    protected override IWorkflowInstanceStore<T> StoreFor<T>() => new XmlWorkflowInstanceStore<T>(Settings);

    protected override async Task<RawRow?> RawRowAsync(Guid id)
    {
        var raw = new AsyncXmlStore<XmlWorkflowInstanceModel>();
        raw.SetSettings(Settings);
        var m = await raw.ReadFirstAsync(x => x.Guid == id);
        return m == null ? null : new RawRow(m.WorkflowName, m.CurrentState, m.Status, m.DataXml);
    }
}

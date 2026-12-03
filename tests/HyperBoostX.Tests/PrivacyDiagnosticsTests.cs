using HyperBoostX.Windows;
using Microsoft.Win32;
using Xunit;

namespace HyperBoostX.Tests;

public sealed class PrivacyDiagnosticsTests
{
    [Fact]public void PolicyAuditDistinguishesUnsetDeniedInvalidAndUnreadable()
    {
        var facts=PrivacyDiagnostics.Inspect(default,(_,name)=>name switch
        {
            "LetAppsAccessCamera"=>new(true,true,2,RegistryValueKind.DWord),
            "LetAppsAccessMicrophone"=>new(true,false,null,null),
            "LetAppsAccessLocation"=>new(false,false,null,null),
            _=>new(true,true,"3",RegistryValueKind.String)
        });
        Assert.Equal("2 · Force deny",facts.Single(f=>f.Name=="Camera app access policy").Value);
        Assert.Equal("Not configured in this policy location",facts.Single(f=>f.Name=="Microphone app access policy").Value);
        Assert.Equal("Unavailable",facts.Single(f=>f.Name=="Location app access policy").Availability);
        Assert.Equal("Limited",facts.Single(f=>f.Name=="Diagnostic data policy").Availability);
        Assert.Contains(facts,f=>f.Name=="Privacy audit scope"&&f.Value.Contains("Effective app permissions",StringComparison.Ordinal));
    }
    [Fact]public void PolicyAuditHonorsCancellationBeforeProviderReads()
    {
        using var cts=new CancellationTokenSource();cts.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(()=>PrivacyDiagnostics.Inspect(cts.Token,(_,_)=>throw new InvalidOperationException("Provider must not be read")));
    }
    [Theory]
    [InlineData(0,"0 · User in control")]
    [InlineData(1,"1 · Force allow")]
    [InlineData(2,"2 · Force deny")]
    public void ExpandedAppPoliciesUseDocumentedValues(int code,string expected)
    {
        var requested=new List<(string Path,string Name)>();
        var facts=PrivacyDiagnostics.Inspect(default,(path,name)=>
        {
            requested.Add((path,name));
            return new(true,true,code,RegistryValueKind.DWord);
        });
        string[] names=["LetAppsAccessAccountInfo","LetAppsAccessContacts","LetAppsAccessCalendar","LetAppsAccessEmail","LetAppsAccessNotifications","LetAppsAccessRadios"];
        string[] labels=["Account information","Contacts","Calendar","Email","Notifications","Radio control"];
        for(var i=0;i<names.Length;i++)
        {
            Assert.Contains((PrivacyDiagnostics.AppPrivacyPath,names[i]),requested);
            var fact=facts.Single(f=>f.Name==labels[i]+" app access policy");
            Assert.Equal(expected,fact.Value);
            Assert.Equal("Available",fact.Availability);
        }
        Assert.Equal(requested.Count,requested.Distinct().Count());
    }
    [Fact]
    public void ExpandedPoliciesDoNotInterpretUnknownValuesAsPermission()
    {
        var facts=PrivacyDiagnostics.Inspect(default,(_,_)=>new(true,true,99,RegistryValueKind.DWord));
        Assert.Equal("Limited",facts.Single(f=>f.Name=="Contacts app access policy").Availability);
        Assert.Equal("Unrecognized policy value",facts.Single(f=>f.Name=="Radio control app access policy").Value);
    }
    [Fact]
    public void PolicyAuditHonorsCancellationDuringProviderRead()
    {
        using var cts=new CancellationTokenSource();
        var reads=0;
        Assert.ThrowsAny<OperationCanceledException>(()=>PrivacyDiagnostics.Inspect(cts.Token,(_,_)=>{
            reads++;
            cts.Cancel();
            return new(true,false,null,null);
        }));
        Assert.Equal(1,reads);
    }
}

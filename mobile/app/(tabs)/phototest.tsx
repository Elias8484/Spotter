import { useState } from 'react';
import { View, Text, Pressable, Image, ActivityIndicator, Alert, StyleSheet } from 'react-native';
import { router } from 'expo-router';
import * as ImagePicker from 'expo-image-picker';
import { useAuth } from '../../context/auth';
import { useTabBarPadding } from '../../hooks/useTabBarPadding';
import { API_BASE } from "../../constants/api";

export default function PhotoTestScreen() {
  const [image, setImage] = useState<string | null>(null);
  const [uploading, setUploading] = useState(false);
  const { token } = useAuth();
  const tabBarPadding = useTabBarPadding();

  const pickImage = async () => {
    const { status } = await ImagePicker.requestMediaLibraryPermissionsAsync();
    if (status !== 'granted') {
      Alert.alert("Permission Denied", "We need access to your photos to upload them.");
      return;
    }

    let result = await ImagePicker.launchImageLibraryAsync({
      mediaTypes: ImagePicker.MediaTypeOptions.Images,
      allowsEditing: true,
      aspect: [4, 3],
      quality: 0.7,
    });

    if (!result.canceled) {
      setImage(result.assets[0].uri);
      await uploadImage(result.assets[0].uri);
    }
  };

  const uploadImage = async (uri: string) => {
    setUploading(true);
    try {
      const formData = new FormData();
      const filename = uri.split('/').pop() || 'upload.jpg';
      const match = /\.(\w+)$/.exec(filename);
      const type = match ? `image/${match[1]}` : `image/jpeg`;

      formData.append('file', {
        uri: uri,
        name: filename.endsWith('.heic') ? 'image.jpg' : filename,
        type: type === 'image/heic' ? 'image/jpeg' : type,
      } as any);

      const response = await fetch(`${API_BASE}/api/uploads/images`, {
        method: 'POST',
        body: formData,
        headers: {
          'Accept': 'application/json',
          'Content-Type': 'multipart/form-data',
          'Authorization': `Bearer ${token}`,
        },
      });

      const result = await response.json();

      if (response.ok) {
        Alert.alert("Success", "Image uploaded successfully!");
        console.log("Public URL:", result.publicUrl);
      } else {
        throw new Error(result || "Upload failed");
      }
    } catch (error: any) {
      Alert.alert("Upload Error", error.message);
    } finally {
      setUploading(false);
    }
  };

  return (
    <View style={[styles.container, { paddingBottom: tabBarPadding }]}>
      <Text style={styles.title}>Upload Photo</Text>
      {image && <Image source={{ uri: image }} style={styles.image} />}
      
      <Pressable style={styles.button} onPress={pickImage} disabled={uploading}>
        {uploading ? <ActivityIndicator color="#000" /> : <Text style={[styles.buttonText, { color: '#000' }]}>Pick & Upload</Text>}
      </Pressable>

      <Pressable style={[styles.button, styles.secondaryButton]} onPress={() => router.push('/all-images')}>
        <Text style={styles.buttonText}>See All Uploaded Images</Text>
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, alignItems: 'center', justifyContent: 'center', backgroundColor: '#000' },
  title: { fontSize: 24, fontWeight: 'bold', marginBottom: 20, color: 'white' },
  image: { width: 300, height: 300, borderRadius: 10, marginBottom: 20 },
  button: { backgroundColor: '#0dd8ac', padding: 15, borderRadius: 8, width: '80%', alignItems: 'center', marginTop: 12 },
  secondaryButton: { backgroundColor: '#2c2c2e' },
  buttonText: { color: 'white', fontWeight: 'bold', fontSize: 16 }
});